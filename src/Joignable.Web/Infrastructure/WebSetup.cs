using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Joignable.Domain.Enums;
using Joignable.Application.Users;
using Joignable.Infrastructure.Persistence;
using Joignable.Web.Account;
using Joignable.Web.Webhooks;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Web.Infrastructure;

internal static class WebSetup
{
    private static readonly CultureInfo[] Cultures = [new("fr-CM"), new("fr")];

    public static IServiceCollection AddJoignableWeb(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.Configure<FeatureOptions>(configuration.GetSection(FeatureOptions.SectionName));

        // Pages en français : les lettres accentuées sortent telles quelles (« reçu », pas « re&#xE7;u »).
        // Les caractères dangereux en HTML (<, >, &, guillemets) restent encodés.
        services.AddWebEncoders(o => o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(
            System.Text.Unicode.UnicodeRanges.All));

        services.AddLocalization(o => o.ResourcesPath = "Resources");
        services.AddRazorPages(o =>
            {
                o.Conventions.AuthorizeFolder("/Profile", Policies.RequireHolder);
                o.Conventions.AuthorizeFolder("/Relations", Policies.RequireHolder);
                o.Conventions.AuthorizeFolder("/Audit", Policies.RequireHolder);
                o.Conventions.AuthorizeFolder("/Settings", Policies.RequireHolder);
                o.Conventions.AuthorizeFolder("/Access", Policies.RequireVerifiedRequester);
                o.Conventions.AuthorizeFolder("/Relay");
                o.Conventions.AuthorizeFolder("/Report");
                o.Conventions.AuthorizeFolder("/Identity");
                o.Conventions.AuthorizeFolder("/Admin", Policies.RequireSuperAdmin);
                // 30 requêtes par minute et par utilisateur sur l’administration (spécifications §10).
                o.Conventions.AddFolderApplicationModelConvention("/Admin", m =>
                    m.EndpointMetadata.Add(new Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute(RateLimits.Admin)));
            })
            .AddViewLocalization()
            .AddDataAnnotationsLocalization(o =>
                o.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));

        services.Configure<RequestLocalizationOptions>(o =>
        {
            o.DefaultRequestCulture = new RequestCulture(Cultures[0]);
            o.SupportedCultures = Cultures;
            o.SupportedUICultures = Cultures;
            o.RequestCultureProviders.Clear(); // Français uniquement dans le MVP.
        });

        // Clés de protection des données en base : le serveur reste sans état.
        services.AddDataProtection()
            .SetApplicationName("Joignable")
            .PersistKeysToDbContext<JoignableDbContext>();
        // Clés chiffrées au repos par le chiffreur des champs (JOI-042).
        services.AddOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>()
            .Configure<Joignable.Application.Abstractions.IFieldEncryptor>((o, encryptor) =>
                o.XmlEncryptor = new Joignable.Infrastructure.Security.FieldXmlEncryptor(encryptor));

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = "__Host-joignable";
                o.Cookie.HttpOnly = true;
                o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.Path = "/";
                o.LoginPath = "/connexion";
                o.AccessDeniedPath = "/erreur/403";
                o.ReturnUrlParameter = "retour";
                // Durée glissante d’un titulaire ; les autres rôles reçoivent une expiration fixe à la
                // connexion, sans prolongation (AllowRefresh = false, voir SessionSignIn).
                o.ExpireTimeSpan = SessionPolicy.Holder;
                o.SlidingExpiration = true;
                o.Events.OnRedirectToAccessDenied = SecondFactorRedirect.OnAccessDeniedAsync;
                o.Events.OnValidatePrincipal = context =>
                    context.HttpContext.RequestServices.GetRequiredService<SessionValidator>().ValidateAsync(context);
            });

        services.AddSingleton<Joignable.Web.Legal.LegalDocuments>();
        services.AddSingleton<PublicUrls>();
        services.AddMemoryCache();
        services.AddSingleton<SessionValidator>();
        services.AddSingleton<IUserSessionInvalidator>(sp => sp.GetRequiredService<SessionValidator>());
        services.AddSingleton<SessionSignIn>();
        services.AddSingleton<PendingVerificationCookie>();
        services.AddScoped<SmsFallback>();
        services.Configure<Joignable.Web.Security.CaptchaOptions>(configuration.GetSection(Joignable.Web.Security.CaptchaOptions.SectionName));
        services.AddScoped<Joignable.Web.Security.CaptchaGate>();
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, VerifiedRequesterHandler>();
        // Second facteur désactivable seulement en développement : vérifié au démarrage, sur la configuration finale.
        services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<Joignable.Infrastructure.Security.AdminOptions>>(
            new SecondFactorOnlyOptionalInDevelopment(environment.IsDevelopment()));

        if (environment.IsProduction() && configuration["Sms:Provider"] == "Simulated")
        {
            throw new InvalidOperationException("Sms:Provider=Simulated est réservé au développement et aux tests.");
        }
        services.AddScoped<WhatsAppLink>();

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.RequireHolder, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Holder)))
            .AddPolicy(Policies.RequireVerifiedRequester, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new VerifiedRequesterRequirement()))
            .AddPolicy(Policies.RequireSuperAdminRole, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.SuperAdmin)))
            .AddPolicy(Policies.RequireSuperAdmin, p => p
                .RequireAuthenticatedUser()
                .RequireRole(nameof(UserRole.SuperAdmin))
                .RequireClaim(JoignableClaims.SecondFactor));

        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            var proxy = configuration.GetSection(ReverseProxyOptions.SectionName).Get<ReverseProxyOptions>() ?? new();
            foreach (var cidr in proxy.KnownNetworks)
            {
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
            }

            if (environment.IsDevelopment())
            {
                o.KnownProxies.Add(IPAddress.Loopback);
                o.KnownProxies.Add(IPAddress.IPv6Loopback);
            }
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimits.PublicToken, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "inconnu",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy(RateLimits.Admin, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonyme",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
            // Création de vérifications : 20 par heure et par adresse (spécifications §10). Les
            // affichages (GET) ne comptent pas.
            o.AddPolicy(RateLimits.VerificationStart, ctx => HttpMethods.IsPost(ctx.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(
                    ctx.Connection.RemoteIpAddress?.ToString() ?? "inconnu",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1) })
                : RateLimitPartition.GetNoLimiter("lecture"));
            // Limite globale : tous les appels viennent de Meta, l’adresse ne distingue rien.
            o.AddPolicy(RateLimits.WhatsAppWebhook, _ => RateLimitPartition.GetFixedWindowLimiter(
                "whatsapp",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) }));
        });

        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.Providers.Add<BrotliCompressionProvider>();
            o.Providers.Add<GzipCompressionProvider>();
        });

        services.AddHsts(o =>
        {
            o.MaxAge = TimeSpan.FromDays(365);
            o.IncludeSubDomains = true;
        });

        services.AddHttpClient();

        services.AddHealthChecks().AddDbContextCheck<JoignableDbContext>("base");

        return services;
    }

    public static async Task ApplyMigrationsIfConfiguredAsync(this WebApplication app)
    {
        // En production, les migrations passent par un exécutable dédié lancé avec le rôle
        // de migration (spécifications §11). Ce raccourci est réservé au développement.
        if (!app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
        await db.Database.MigrateAsync();
    }

    public static WebApplication UseJoignablePipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/erreur");
            app.UseHsts();
        }

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseResponseCompression();
        app.UseStatusCodePagesWithReExecute("/erreur/{0}");
        app.UseRequestLocalization();

        app.UseMiddleware<AdminNetworkFilter>();
        app.UseMiddleware<Joignable.Web.Security.ReadOnlyModeMiddleware>();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/sante").DisableHttpMetrics();
        app.MapWhatsAppWebhook();
        app.MapStaticAssets();
        app.MapRazorPages().WithStaticAssets();

        return app;
    }
}

/// <summary>Refuse <c>Admin:RequireSecondFactor=false</c> hors développement.</summary>
internal sealed class SecondFactorOnlyOptionalInDevelopment(bool isDevelopment)
    : Microsoft.Extensions.Options.IValidateOptions<Joignable.Infrastructure.Security.AdminOptions>
{
    public Microsoft.Extensions.Options.ValidateOptionsResult Validate(string? name, Joignable.Infrastructure.Security.AdminOptions options) =>
        options is { RequireSecondFactor: false } && !isDevelopment
            ? Microsoft.Extensions.Options.ValidateOptionsResult.Fail("Admin:RequireSecondFactor=false est réservé au développement.")
            : Microsoft.Extensions.Options.ValidateOptionsResult.Success;
}
