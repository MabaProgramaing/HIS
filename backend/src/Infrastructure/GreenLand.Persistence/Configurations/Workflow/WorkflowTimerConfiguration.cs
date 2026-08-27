using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowTimerConfiguration : IEntityTypeConfiguration<WorkflowTimer>
{
    public void Configure(EntityTypeBuilder<WorkflowTimer> builder)
    {
        builder.ToTable("WorkflowTimers", "workflow");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.WorkflowInstanceId).IsRequired();
        builder.Property(t => t.TimerType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.DueAt).IsRequired();

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(t => t.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowStepInstance>().WithMany()
            .HasForeignKey(t => t.StepInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowTask>().WithMany()
            .HasForeignKey(t => t.TaskId).OnDelete(DeleteBehavior.Restrict);

        // The timer dispatcher's claim query scans by status + due time.
        builder.HasIndex(t => new { t.Status, t.DueAt });
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
