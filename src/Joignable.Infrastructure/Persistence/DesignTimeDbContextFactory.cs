using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Joignable.Infrastructure.Persistence;

/// <summary>
/// Utilisée par <c>dotnet ef</c> et par l’exécutable de migration, sans démarrer l’application.
/// Chaîne de connexion, par ordre de priorité : argument <c>--connection</c> de l’exécutable,
/// fichier désigné par <c>JOIGNABLE_MIGRATIONS_CONNECTION_FILE</c> (secret Docker),
/// variable <c>JOIGNABLE_MIGRATIONS_CONNECTION</c>, puis la base de développement locale
/// (port <c>JOIGNABLE_DB_PORT</c>, 5432 par défaut).
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JoignableDbContext>
{
    private static string DevelopmentConnection =>
        $"Host=localhost;Port={Environment.GetEnvironmentVariable("JOIGNABLE_DB_PORT") ?? "5432"};" +
        "Database=joignable;Username=joignable_migrator;Password=dev-migrator";

    public JoignableDbContext CreateDbContext(string[] args)
    {
        var file = Environment.GetEnvironmentVariable("JOIGNABLE_MIGRATIONS_CONNECTION_FILE");
        var connectionString = !string.IsNullOrWhiteSpace(file)
            ? File.ReadAllText(file).Trim()
            : Environment.GetEnvironmentVariable("JOIGNABLE_MIGRATIONS_CONNECTION") ?? DevelopmentConnection;

        var options = new DbContextOptionsBuilder<JoignableDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new JoignableDbContext(options);
    }
}
