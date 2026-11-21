using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core. Les tables métier (spécifications §4) arrivent avec les jalons M2 à M4 ;
/// pour l’instant il porte les clés de protection des données, gardées en base pour que
/// le serveur reste sans état.
/// </summary>
public sealed class JoignableDbContext(DbContextOptions<JoignableDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JoignableDbContext).Assembly);
    }
}
