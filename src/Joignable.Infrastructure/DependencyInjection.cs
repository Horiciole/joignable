using Joignable.Application.Abstractions;
using Joignable.Domain.Access;
using Joignable.Infrastructure.Contacts;
using Joignable.Infrastructure.Messaging;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
            // Les configurations d’entités arrivent avec les tables métier (M2 à M4).
            o.ConfigureWarnings(w => w.Ignore(CoreEventId.NoEntityTypeConfigurationsWarning));
        });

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
