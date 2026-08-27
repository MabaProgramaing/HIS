using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", "hr");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(n => n.Channel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(n => n.Subject).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(4000).IsRequired();
        builder.Property(n => n.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(n => n.ReferenceEntityType).HasMaxLength(100);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(n => n.RecipientEmployeeId).OnDelete(DeleteBehavior.Restrict);

        // The self-service inbox query's exact filter (recipient + unread-count).
        builder.HasIndex(n => new { n.RecipientEmployeeId, n.IsRead });

        // The recurring scan jobs' dedup check: "have I already notified about this exact record recently".
        builder.HasIndex(n => new { n.Type, n.ReferenceEntityType, n.ReferenceEntityId });

        builder.HasIndex(n => n.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
