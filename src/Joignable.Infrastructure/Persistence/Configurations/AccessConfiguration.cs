using Joignable.Domain.Access;
using Joignable.Domain.Identity;
using Joignable.Domain.Profiles;
using Joignable.Domain.Reports;
using Joignable.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

internal sealed class IdentityCheckConfiguration : IEntityTypeConfiguration<IdentityCheck>
{
    public void Configure(EntityTypeBuilder<IdentityCheck> builder)
    {
        builder.ToTable("IdentityChecks");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.FirstName).HasMaxLength(IdentityCheck.NameMaxLength).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(IdentityCheck.NameMaxLength).IsRequired();
        builder.Property(c => c.DocumentBlobKey).HasMaxLength(64);
        builder.Property(c => c.SelfieBlobKey).HasMaxLength(64);
        builder.Property(c => c.RejectReason).HasMaxLength(500);
        builder.Ignore(c => c.FullName);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.Status, c.SubmittedAt });
        builder.HasIndex(c => c.UserId);
        builder.HasIndex(c => c.RetainUntil);
    }
}

internal sealed class AccessRequestConfiguration : IEntityTypeConfiguration<AccessRequest>
{
    public void Configure(EntityTypeBuilder<AccessRequest> builder)
    {
        builder.ToTable("AccessRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.ReasonText).HasMaxLength(AccessRequest.ReasonTextMaxLength);
        // DenyReason vit avec le service de décision (Domain.Access) : convertie en texte comme les autres énumérations.
        builder.Property(r => r.DenyReason).HasConversion<string>();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.RequesterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Profile>().WithMany().HasForeignKey(r => r.ProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.RequesterId, r.CreatedAt });
        builder.HasIndex(r => new { r.ProfileId, r.CreatedAt });
    }
}

internal sealed class ProfileSearchConfiguration : IEntityTypeConfiguration<ProfileSearch>
{
    public void Configure(EntityTypeBuilder<ProfileSearch> builder)
    {
        builder.ToTable("ProfileSearches");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.RequesterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.RequesterId, s.At });
    }
}

internal sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("Reports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Text).HasMaxLength(Report.TextMaxLength).IsRequired();
        builder.Property(r => r.Decision).HasMaxLength(1000);
        builder.Ignore(r => r.IsOpen);
        builder.HasIndex(r => new { r.Status, r.CreatedAt });
        builder.HasIndex(r => r.AccessLogId);
        builder.HasIndex(r => r.RequestId);
        builder.HasIndex(r => new { r.SubjectUserId, r.Status });
    }
}
