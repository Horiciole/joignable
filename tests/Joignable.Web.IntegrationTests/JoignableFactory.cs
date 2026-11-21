using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace Joignable.Web.IntegrationTests;

/// <summary>
/// Démarre l’application sur une vraie base PostgreSQL jetable (Testcontainers).
/// Exige Docker sur la machine qui lance les tests.
/// </summary>
public sealed class JoignableFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("joignable")
        .Build();

    public async Task InitializeAsync() => await _db.StartAsync();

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
            static string Key() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Joignable"] = _db.GetConnectionString(),
                ["Database:MigrateOnStartup"] = "true",
                ["Crypto:CurrentKeyId"] = "test",
                ["Crypto:EncryptionKeys:test"] = Key(),
                ["Crypto:LookupKey"] = Key(),
                ["Crypto:Pepper"] = Key(),
            });
        });
    }
}

[CollectionDefinition(Name)]
public sealed class WebFixtureGroup : ICollectionFixture<JoignableFactory>
{
    public const string Name = "web";
}
