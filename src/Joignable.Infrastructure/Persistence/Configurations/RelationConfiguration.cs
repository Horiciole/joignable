using Joignable.Domain.Notifications;
using Joignable.Domain.Profiles;
using Joignable.Domain.Relations;
using Joignable.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

internal sealed class RelationConfiguration : IEntityTypeConfiguration<Relation>
{
    public void Configure(EntityTypeBuilder<Relation> builder)
    {
        builder.ToTable("Relations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FirstName).HasMaxLength(Relation.NameMaxLength).IsRequired();
        builder.Property(r => r.LastName).HasMaxLength(Relation.NameMaxLength).IsRequired();
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasOne<Profile>().WithMany().HasForeignKey(r => r.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(r => new { r.ProfileId, r.PhoneHash }).IsUnique().HasFilter("\"PhoneHash\" IS NOT NULL");
        builder.HasIndex(r => new { r.ProfileId, r.Priority });
        builder.HasIndex(r => r.InviteTokenHash).IsUnique().HasFilter("\"InviteTokenHash\" IS NOT NULL");
        builder.HasIndex(r => r.UserId);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Message).HasMaxLength(500).IsRequired();
        builder.Property(n => n.Link).HasMaxLength(200);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => new { n.UserId, n.ReadAt });
    }
}
