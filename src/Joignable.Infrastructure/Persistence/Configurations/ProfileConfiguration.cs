using Joignable.Domain.Profiles;
using Joignable.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> builder)
    {
        builder.ToTable("Profiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        foreach (var name in new[] { nameof(Profile.FirstName), nameof(Profile.LastName), nameof(Profile.City),
            nameof(Profile.FirstNameNormalized), nameof(Profile.LastNameNormalized), nameof(Profile.CityNormalized) })
        {
            builder.Property(name).HasMaxLength(Profile.NameMaxLength).IsRequired();
        }

        builder.Property(p => p.PublicToken).HasMaxLength(43).IsRequired();
        builder.Property(p => p.ShortCode).HasMaxLength(Profile.ShortCodeLength).IsRequired();

        builder.HasOne<User>().WithOne().HasForeignKey<Profile>(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.UserId).IsUnique();
        builder.HasIndex(p => p.PublicToken).IsUnique();
        builder.HasIndex(p => p.ShortCode).IsUnique();
        builder.HasIndex(p => new { p.LastNameNormalized, p.FirstNameNormalized, p.CityNormalized });
    }
}
