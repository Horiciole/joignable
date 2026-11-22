using Joignable.Domain.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Joignable.Infrastructure.Persistence.Configurations;

internal sealed class OutboxConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("Outbox");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.ToEnc).IsRequired();
        builder.Property(m => m.Template).HasMaxLength(64).IsRequired();
        builder.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(m => m.LastError).HasMaxLength(200);

        // Le passage d’envoi ne lit que les messages en attente : index partiel.
        builder.HasIndex(m => m.NextAttemptAt).HasFilter("\"Status\" = 'Pending'");
        builder.HasIndex(m => m.SentAt).HasFilter("\"SentAt\" IS NOT NULL");
    }
}
