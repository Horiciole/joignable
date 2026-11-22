using Joignable.Domain.Verifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

internal sealed class VerificationConfiguration : IEntityTypeConfiguration<Verification>
{
    public void Configure(EntityTypeBuilder<Verification> builder)
    {
        builder.ToTable("Verifications");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.ExpectedPhoneHash).IsRequired();
        builder.Property(v => v.CodeHash).IsRequired();
        builder.Property(v => v.ProviderMessageId).HasMaxLength(256);
        // Concurrence optimiste : deux messages simultanés ne valident pas deux fois la même ligne.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasIndex(v => v.ProviderMessageId).IsUnique();
        builder.HasIndex(v => new { v.ExpectedPhoneHash, v.Status });
    }
}
