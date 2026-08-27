using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("InboxMessages", "inbox");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.MessageId).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Source).HasMaxLength(50).IsRequired();
        builder.Property(m => m.MessageType).HasMaxLength(200).IsRequired();
        builder.Property(m => m.ReceivedAt).IsRequired();
        builder.Property(m => m.ProcessedAt).IsRequired();
        builder.Property(m => m.ResultHash).HasMaxLength(128);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        // One processed record per (source, message id) — the idempotency key.
        builder.HasIndex(m => new { m.Source, m.MessageId }).IsUnique();
    }
}
