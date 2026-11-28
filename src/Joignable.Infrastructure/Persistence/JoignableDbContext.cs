using Joignable.Application.Abstractions;
using Joignable.Domain.Access;
using Joignable.Domain.Audit;
using Joignable.Domain.Identity;
using Joignable.Domain.Reports;
using Joignable.Domain.Consents;
using Joignable.Domain.Invites;
using Joignable.Domain.Outbox;
using Joignable.Domain.Notifications;
using Joignable.Domain.Profiles;
using Joignable.Domain.Relations;
using Joignable.Domain.Users;
using Joignable.Domain.Verifications;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core (spécifications §4). Il porte aussi les clés de protection des données,
/// gardées en base pour que le serveur reste sans état.
/// </summary>
public sealed class JoignableDbContext(DbContextOptions<JoignableDbContext> options)
    : DbContext(options), IDataProtectionKeyContext, IUnitOfWork
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserRoleAssignment> UserRoles => Set<UserRoleAssignment>();

    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    public DbSet<EmailVerification> EmailVerifications => Set<EmailVerification>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<Relation> Relations => Set<Relation>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<IdentityCheck> IdentityChecks => Set<IdentityCheck>();

    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();

    public DbSet<ProfileSearch> ProfileSearches => Set<ProfileSearch>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<Verification> Verifications => Set<Verification>();

    public DbSet<ConsentDocument> ConsentDocuments => Set<ConsentDocument>();

    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    public DbSet<PilotInvite> PilotInvites => Set<PilotInvite>();

    public DbSet<AccessLogEntry> AccessLog => Set<AccessLogEntry>();

    public DbSet<AdminAuditEntry> AdminAuditLog => Set<AdminAuditEntry>();

    public DbSet<AuditCheckpoint> AuditCheckpoints => Set<AuditCheckpoint>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public async Task<T> InTransactionAsync<T>(
        Func<CancellationToken, Task<(T Result, bool Commit)>> work, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var (result, commit) = await work(cancellationToken);
        if (commit)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            await transaction.RollbackAsync(cancellationToken);
            ChangeTracker.Clear();
        }

        return result;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Énumérations en texte : la base reste lisible et l’ordre des valeurs peut changer sans migration.
        foreach (var enumType in EnumConventions.DomainEnums)
        {
            configurationBuilder.Properties(enumType).HaveConversion<string>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JoignableDbContext).Assembly);
        EnumConventions.AddCheckConstraints(modelBuilder);
    }
}
