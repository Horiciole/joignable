using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Access;
using Joignable.Infrastructure.Audit;
using Joignable.Infrastructure.Contacts;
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

        // Fournisseurs à choisir (questions ouvertes des spécifications §12).
        services.AddSingleton<ISmsSender, NullSmsSender>();
        services.AddSingleton<IEmailSender, NullEmailSender>();

        return services;
    }
}
