using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Integration;

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> builder)
    {
        builder.ToTable("WebhookDeliveries", "integration");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.EventType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Payload).IsRequired();
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(d => d.NextAttemptAt).IsRequired();
        builder.Property(d => d.LastError).HasMaxLength(500);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        // The worker looks for what is pending and due.
        builder.HasIndex(d => new { d.Status, d.NextAttemptAt });

        // One event, one delivery per subscription: a re-published event cannot be sent twice.
        builder.HasIndex(d => new { d.WebhookSubscriptionId, d.EventId }).IsUnique();

        builder.HasOne<WebhookSubscription>().WithMany().HasForeignKey(d => d.WebhookSubscriptionId).OnDelete(DeleteBehavior.Restrict);
    }
}
