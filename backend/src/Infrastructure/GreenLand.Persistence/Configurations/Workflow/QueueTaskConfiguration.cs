using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class QueueTaskConfiguration : IEntityTypeConfiguration<QueueTask>
{
    public void Configure(EntityTypeBuilder<QueueTask> builder)
    {
        builder.ToTable("QueueTasks", "workflow");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.SourceModule).IsRequired().HasMaxLength(50);
        builder.Property(t => t.SourceEntityType).IsRequired().HasMaxLength(100);
        builder.Property(t => t.SourceEntityId).IsRequired().HasMaxLength(100);
        builder.Property(t => t.QueueKey).IsRequired().HasMaxLength(QueueTask.MaxKeyLength);
        builder.Property(t => t.Title).IsRequired().HasMaxLength(QueueTask.MaxTitleLength);
        builder.Property(t => t.Instructions).HasMaxLength(QueueTask.MaxTextLength);
        builder.Property(t => t.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.CompletionNote).HasMaxLength(QueueTask.MaxTextLength);
        builder.Property(t => t.CancellationReason).HasMaxLength(QueueTask.MaxTextLength);
        builder.Property(t => t.DeepLink).HasMaxLength(500);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(t => t.CompletedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(t => t.CancelledBy).OnDelete(DeleteBehavior.Restrict);

        // The queue worklist, the escalation sweep, a person's own work and a subject's history.
        builder.HasIndex(t => new { t.QueueKey, t.Status, t.DueAt });
        builder.HasIndex(t => new { t.Status, t.DueAt });
        builder.HasIndex(t => new { t.AssigneeId, t.Status });
        builder.HasIndex(t => new { t.SourceModule, t.SourceEntityType, t.SourceEntityId });
        builder.HasIndex(t => t.SeriesId);
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
