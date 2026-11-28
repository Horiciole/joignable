using Joignable.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

// Journaux à ajout seul : la migration retire UPDATE et DELETE au rôle de l’application.
// Aucune clé étrangère : une trace survit à la suppression de ce qu’elle désigne.

internal sealed class AccessLogConfiguration : IEntityTypeConfiguration<AccessLogEntry>
{
    public void Configure(EntityTypeBuilder<AccessLogEntry> builder)
    {
        builder.ToTable("AccessLog");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).UseIdentityAlwaysColumn();
        builder.Property(e => e.PrevHash).IsRequired();
        builder.Property(e => e.RowHash).IsRequired();

        builder.HasIndex(e => new { e.ProfileId, e.At });
        builder.HasIndex(e => new { e.RequesterId, e.At });
        builder.HasIndex(e => e.RequestId);
    }
}

internal sealed class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditEntry>
{
    public void Configure(EntityTypeBuilder<AdminAuditEntry> builder)
    {
        builder.ToTable("AdminAuditLog");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).UseIdentityAlwaysColumn();
        builder.Property(e => e.Action).HasMaxLength(64).IsRequired();
        builder.Property(e => e.TargetKind).HasMaxLength(64).IsRequired();
        builder.Property(e => e.TargetId).HasMaxLength(64);
        builder.Property(e => e.Reason).HasMaxLength(1000);
        builder.Property(e => e.PrevHash).IsRequired();
        builder.Property(e => e.RowHash).IsRequired();

        builder.HasIndex(e => new { e.AdminId, e.At });
        builder.HasIndex(e => new { e.TargetKind, e.TargetId });
    }
}

internal sealed class AuditCheckpointConfiguration : IEntityTypeConfiguration<AuditCheckpoint>
{
    public void Configure(EntityTypeBuilder<AuditCheckpoint> builder)
    {
        builder.ToTable("AuditCheckpoints");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Journal).HasMaxLength(32).IsRequired();
        builder.Property(c => c.RowHash).IsRequired();
        builder.HasIndex(c => new { c.Journal, c.LastId });
    }
}
