using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowTaskConfiguration : IEntityTypeConfiguration<WorkflowTask>
{
    public void Configure(EntityTypeBuilder<WorkflowTask> builder)
    {
        builder.ToTable("WorkflowTasks", "workflow");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.WorkflowInstanceId).IsRequired();
        builder.Property(t => t.StepInstanceId).IsRequired();
        builder.Property(t => t.StepKey).IsRequired().HasMaxLength(100);
        builder.Property(t => t.TaskType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Title).IsRequired().HasMaxLength(300);
        builder.Property(t => t.SourceModule).IsRequired().HasMaxLength(50);
        builder.Property(t => t.SourceEntityType).IsRequired().HasMaxLength(100);
        builder.Property(t => t.SourceEntityId).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Priority).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Decision).HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.CompletionComment).HasMaxLength(2000);
        builder.Property(t => t.DeepLink).HasMaxLength(500);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(t => t.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowStepInstance>().WithMany()
            .HasForeignKey(t => t.StepInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.Restrict);

        // The unified-inbox query dimensions (SWF-DATA-007).
        builder.HasIndex(t => new { t.AssigneeId, t.Status });
        builder.HasIndex(t => new { t.Status, t.DueAt });
        builder.HasIndex(t => new { t.WorkflowInstanceId, t.Status });
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
