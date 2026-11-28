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
using Microsoft.Extensions.Options;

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
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(VerificationSettings.SectionName).Get<VerificationSettings>() ?? new VerificationSettings());
        services.AddScoped<WhatsAppInboundProcessor>();
        services.AddScoped<LoginService>();
        services.AddScoped<UserSessions>();
        services.AddScoped<ConsentService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<Joignable.Application.Identity.IIdentityCheckRepository, IdentityCheckRepository>();
        services.AddScoped<Joignable.Application.Identity.IdentityService>();
        services.AddScoped<Joignable.Application.Identity.RequesterSignupService>();
        services.AddSingleton<Joignable.Application.Identity.IImageSanitizer, Joignable.Infrastructure.Identity.ImageSanitizer>();
        services.AddSingleton<Joignable.Application.Identity.IIdentityFileStore, Joignable.Infrastructure.Identity.EncryptedIdentityFileStore>();
        services.AddScoped<Joignable.Application.Access.IAccessRequestRepository, AccessRequestRepository>();
        services.AddScoped<Joignable.Application.Access.AccessService>();
        services.AddScoped<Joignable.Application.Access.ProfileSearchService>();
        services.AddScoped<Joignable.Application.Access.RelayService>();
        services.AddScoped<Joignable.Application.Reports.IReportRepository, ReportRepository>();
        services.AddScoped<Joignable.Application.Reports.ReportService>();
        services.AddScoped<EmailVerificationService>();
        services.AddScoped<IEmailVerificationRepository, EmailVerificationRepository>();
        services.AddSingleton<IEmailTemplate>(sp => new EmailVerificationTemplate(
            sp.GetRequiredService<IConfiguration>()["App:PublicBaseUrl"] is { Length: > 0 } url ? url : "https://joignable.net"));
        services.AddScoped<IAccessLogQueries, AccessLogQueries>();
        services.AddScoped<Joignable.Application.Relations.IRelationRepository, RelationRepository>();
        services.AddScoped<Joignable.Application.Relations.RelationContacts>();
        services.AddScoped<Joignable.Application.Relations.RelationService>();
        services.AddScoped<IVerificationEffect, Joignable.Application.Relations.RelationVerificationEffect>();
        services.AddScoped<Joignable.Application.Notifications.INotificationRepository, NotificationRepository>();
        services.AddScoped<Joignable.Application.Notifications.NotificationService>();
        services.AddSingleton<IEmailTemplate>(sp => new Joignable.Application.Notifications.NotificationEmailTemplate(
            sp.GetRequiredService<IConfiguration>()["App:PublicBaseUrl"] is { Length: > 0 } url ? url : "https://joignable.net"));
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
        services.AddSingleton<AbuseDetectionJob>();
        services.AddOptions<RetentionOptions>().Bind(configuration.GetSection(RetentionOptions.SectionName));
        services.AddSingleton<IEmailTemplate, AuditAnchorTemplate>();
        services.AddSingleton<RetentionJob>();
        services.AddSingleton<ChainVerificationJob>();
        services.AddSingleton<AuditPurgeJob>();
        services.AddHostedService(sp => sp.GetRequiredService<RetentionJob>());
        services.AddHostedService(sp => sp.GetRequiredService<ChainVerificationJob>());
        services.AddHostedService(sp => sp.GetRequiredService<AuditPurgeJob>());
        services.AddHostedService(sp => sp.GetRequiredService<AbuseDetectionJob>());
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

        // SMS (JOI-006) : « Simulated » en développement (boîte /dev/sms), « None » sans fournisseur, ou un fournisseur
        // réel : Twilio, Vonage, Infobip (docs/integrations/whatsapp-et-sms.md). E-mail : SMTP s’il est configuré (JOI-005).
        services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection(SmsSettings.SectionName).Get<SmsSettings>() ?? new SmsSettings());
        services.AddOptions<SmsProviderOptions>()
            .Bind(configuration.GetSection(SmsProviderOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SmsProviderOptions>, SmsProviderOptionsValidator>();
        services.AddSingleton<SimulatedSmsSender>();
        services.AddSingleton<NullSmsSender>();
        services.AddHttpClient<TwilioSmsSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient<VonageSmsSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddHttpClient<InfobipSmsSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<ISmsSender>(sp => sp.GetRequiredService<IOptions<SmsProviderOptions>>().Value.Provider switch
        {
            "Simulated" => sp.GetRequiredService<SimulatedSmsSender>(),
            "Twilio" => sp.GetRequiredService<TwilioSmsSender>(),
            "Vonage" => sp.GetRequiredService<VonageSmsSender>(),
            "Infobip" => sp.GetRequiredService<InfobipSmsSender>(),
            _ => sp.GetRequiredService<NullSmsSender>(),
        });
        services.AddScoped<SmsFallbackService>();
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
