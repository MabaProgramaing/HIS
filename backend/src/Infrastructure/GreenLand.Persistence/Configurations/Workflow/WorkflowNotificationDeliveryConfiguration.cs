using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowNotificationDeliveryConfiguration : IEntityTypeConfiguration<WorkflowNotificationDelivery>
{
    public void Configure(EntityTypeBuilder<WorkflowNotificationDelivery> builder)
    {
        builder.ToTable("WorkflowNotificationDeliveries", "workflow");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.NotificationId).IsRequired();
        builder.Property(d => d.Channel).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.RecipientAddress).IsRequired().HasMaxLength(320);
        builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.LastError).HasMaxLength(1000);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowNotification>().WithMany()
            .HasForeignKey(d => d.NotificationId).OnDelete(DeleteBehavior.Restrict);

        // The email dispatcher's claim query scans by status.
        builder.HasIndex(d => d.Status);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
