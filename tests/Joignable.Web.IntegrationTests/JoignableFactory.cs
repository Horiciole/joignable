using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using Joignable.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Joignable.Web.IntegrationTests;

/// <summary>
/// Démarre l’application sur une vraie base PostgreSQL jetable (Testcontainers), avec les mêmes rôles
/// qu’en production : <c>deploy/postgres/init/01-roles.sh</c> les crée, les migrations passent par
/// <c>joignable_migrator</c> et l’application se connecte en <c>joignable_app</c>.
/// Exige Docker sur la machine qui lance les tests.
/// </summary>
public sealed class JoignableFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string MigratorPassword = "test-migrator";
    private const string AppPassword = "test-app";
    private const string MaintenancePassword = "test-maintenance";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("joignable")
        .WithEnvironment("JOIGNABLE_MIGRATOR_PASSWORD", MigratorPassword)
        .WithEnvironment("JOIGNABLE_APP_PASSWORD", AppPassword)
        .WithEnvironment("JOIGNABLE_MAINTENANCE_PASSWORD", MaintenancePassword)
        .WithResourceMapping(
            File.ReadAllBytes(Path.Combine(RepositoryRoot(), "deploy", "postgres", "init", "01-roles.sh")),
            FilePath.Of("/docker-entrypoint-initdb.d/01-roles.sh"))
        .Build();

    public const string WhatsAppAppSecret = "test-whatsapp-secret";
    public const string WhatsAppVerifyToken = "test-verify-token";

    // Une seule fois par instance : un hôte dérivé (WithWebHostBuilder) lit et écrit les mêmes données.
    private readonly string _encryptionKey = Key();
    private readonly string _lookupKey = Key();
    private readonly string _pepper = Key();

    /// <summary>Connexion du rôle de l’application (droits limités).</summary>
    public string AppConnectionString => ConnectionFor("joignable_app", AppPassword);

    /// <summary>Connexion du superutilisateur du conteneur, pour préparer ou inspecter la base.</summary>
    public string AdminConnectionString => _db.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();

        var options = new DbContextOptionsBuilder<JoignableDbContext>()
            .UseNpgsql(ConnectionFor("joignable_migrator", MigratorPassword))
            .Options;
        await using var context = new JoignableDbContext(options);
        await context.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _db.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Joignable"] = AppConnectionString,
                ["ConnectionStrings:Maintenance"] = ConnectionFor("joignable_maintenance", MaintenancePassword),
                ["Database:MigrateOnStartup"] = "false",
                ["Crypto:CurrentKeyId"] = "test",
                ["Crypto:EncryptionKeys:test"] = _encryptionKey,
                ["Crypto:LookupKey"] = _lookupKey,
                ["Crypto:Pepper"] = _pepper,
                // Tâches de fond lancées à la main par les tests (RunOnceAsync).
                ["Jobs:Enabled"] = "false",
                ["WhatsApp:AppSecret"] = WhatsAppAppSecret,
                ["WhatsApp:VerifyToken"] = WhatsAppVerifyToken,
            });
        });
    }

    private static string Key() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private string ConnectionFor(string username, string password) =>
        new NpgsqlConnectionStringBuilder(_db.GetConnectionString()) { Username = username, Password = password }
            .ConnectionString;

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Joignable.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Racine du dépôt introuvable (Joignable.sln).");
    }
}

[CollectionDefinition(Name)]
public sealed class WebFixtureGroup : ICollectionFixture<JoignableFactory>
{
    public const string Name = "web";
}
