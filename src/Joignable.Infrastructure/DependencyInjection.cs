using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Outbox;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Access;
using Joignable.Infrastructure.Audit;
using Joignable.Infrastructure.Contacts;
using Joignable.Infrastructure.Jobs;
using Joignable.Infrastructure.Messaging;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.Persistence.Repositories;
using Joignable.Infrastructure.Security;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddJoignableInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Lecture paresseuse : la configuration finale (secrets, tests) est connue à la résolution.
        services.AddDbContext<JoignableDbContext>((sp, o) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Joignable");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:Joignable n’est pas configurée.");
            }

            o.UseNpgsql(connectionString);
        });
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<JoignableDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IVerificationRepository, VerificationRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<IPilotInviteRepository, PilotInviteRepository>();
        services.AddScoped<UserContacts>();
        services.AddScoped<PilotInviteService>();
        services.AddScoped<VerificationService>();
        services.AddScoped<WhatsAppInboundProcessor>();
        services.AddScoped<LoginService>();
        services.AddScoped<UserSessions>();
        services.AddScoped<ConsentService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<IProfileRepository, ProfileRepository>();
        services.AddScoped<SecondFactorService>();
        services.AddScoped<IRecoveryCodeRepository, RecoveryCodeRepository>();
        services.AddSingleton<ITotp, TotpService>();
        services.AddSingleton<ISuperAdminDirectory, SuperAdminDirectory>();
        services.AddOptions<AdminOptions>()
            .Bind(configuration.GetSection(AdminOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<OutboxWriter>();
        services.AddScoped<OutboxDispatcher>();
        services.AddSingleton<EmailTemplateRegistry>();
        services.AddSingleton<IEmailTemplate, TestEmailTemplate>();
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>()
            .GetSection(OutboxSettings.SectionName).Get<OutboxSettings>() ?? new OutboxSettings());

        // Tâches de fond (spécifications §10) : enregistrées aussi comme singletons pour RunOnceAsync.
        services.AddOptions<JobsOptions>().Bind(configuration.GetSection(JobsOptions.SectionName));
        services.AddScoped<PostgresJobLock>();
        services.AddSingleton<OutboxDispatchJob>();
        services.AddSingleton<ExpirationJob>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatchJob>());
        services.AddHostedService(sp => sp.GetRequiredService<ExpirationJob>());
        services.AddSingleton<ReencryptionJob>();
        services.AddHostedService(sp => sp.GetRequiredService<ReencryptionJob>());
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IAuditChainVerifier, AuditChainVerifier>();

        services.AddOptions<WhatsAppOptions>().Bind(configuration.GetSection(WhatsAppOptions.SectionName));
        services.AddOptions<CryptoOptions>()
            .Bind(configuration.GetSection(CryptoOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IFieldEncryptor, AesGcmFieldEncryptor>();
        services.AddSingleton<ILookupHasher, HmacLookupHasher>();
        services.AddSingleton<ISecretHasher, PepperedSecretHasher>();
        services.AddSingleton<ISecretGenerator, SecretGenerator>();
        services.AddSingleton<IPhoneNormalizer, PhoneNormalizer>();
        services.AddSingleton<IContactMasker, ContactMasker>();
        services.AddSingleton<IAccessDecisionService, AccessDecisionService>();

        // SMS : fournisseur à choisir (JOI-006). E-mail : SMTP s’il est configuré (JOI-005).
        services.AddSingleton<ISmsSender, NullSmsSender>();
        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<NullEmailSender>();
        services.AddSingleton<IEmailSender>(sp =>
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SmtpOptions>>().Value.IsConfigured
                ? sp.GetRequiredService<SmtpEmailSender>()
                : sp.GetRequiredService<NullEmailSender>());

        return services;
    }
}
