using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowStepInstanceConfiguration : IEntityTypeConfiguration<WorkflowStepInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowStepInstance> builder)
    {
        builder.ToTable("WorkflowStepInstances", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.StepOrder).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.EnteredAt).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowInstance>().WithMany().HasForeignKey(s => s.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowStepDefinition>().WithMany().HasForeignKey(s => s.WorkflowStepDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.OverrideApproverEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.WorkflowInstanceId);

        // EvaluateSlaBreachesAsync's exact filter: pending steps whose SLA clock has elapsed.
        builder.HasIndex(s => new { s.Status, s.SlaDueAt });

        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
