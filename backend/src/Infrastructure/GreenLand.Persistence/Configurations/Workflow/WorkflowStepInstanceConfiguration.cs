using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowStepInstanceConfiguration : IEntityTypeConfiguration<WorkflowStepInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowStepInstance> builder)
    {
        builder.ToTable("PlatformWorkflowStepInstances", "workflow");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.WorkflowInstanceId).IsRequired();
        builder.Property(s => s.StepKey).IsRequired().HasMaxLength(100);
        builder.Property(s => s.StepType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.Notes).HasMaxLength(2000);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(s => s.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.WorkflowInstanceId, s.Status });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
