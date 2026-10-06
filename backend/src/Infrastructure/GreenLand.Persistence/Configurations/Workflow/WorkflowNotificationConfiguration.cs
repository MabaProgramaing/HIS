using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowNotificationConfiguration : IEntityTypeConfiguration<WorkflowNotification>
{
    public void Configure(EntityTypeBuilder<WorkflowNotification> builder)
    {
        builder.ToTable("WorkflowNotifications", "workflow");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.RecipientId).IsRequired();
        builder.Property(n => n.Title).IsRequired().HasMaxLength(300);
        builder.Property(n => n.Body).IsRequired().HasMaxLength(2000);
        builder.Property(n => n.TitleKey).HasMaxLength(120);
        builder.Property(n => n.BodyKey).HasMaxLength(120);
        builder.Property(n => n.MessageParams).HasMaxLength(2000);
        builder.Property(n => n.Category).IsRequired().HasMaxLength(50);
        builder.Property(n => n.DeepLink).HasMaxLength(500);

        builder.Property(n => n.CreatedAt).IsRequired();
        builder.Property(n => n.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(n => n.RecipientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(n => n.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowTask>().WithMany()
            .HasForeignKey(n => n.TaskId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => new { n.RecipientId, n.ReadAt });
        builder.HasIndex(n => n.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
