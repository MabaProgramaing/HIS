using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", "outbox");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.EventId).IsRequired();
        builder.HasIndex(m => m.EventId).IsUnique();

        builder.Property(m => m.EventType).HasMaxLength(200).IsRequired();
        builder.Property(m => m.SchemaVersion).IsRequired();
        builder.Property(m => m.AggregateType).HasMaxLength(100).IsRequired();
        builder.Property(m => m.AggregateId).IsRequired();
        builder.Property(m => m.CorrelationId).IsRequired();
        builder.Property(m => m.Payload).IsRequired();
        builder.Property(m => m.OccurredAt).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.AttemptCount).IsRequired();
        builder.Property(m => m.Error).HasMaxLength(2000);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        // The dispatcher polls Pending rows oldest-first.
        builder.HasIndex(m => new { m.Status, m.OccurredAt });
    }
}
