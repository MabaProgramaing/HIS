using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowStepDefinitionConfiguration : IEntityTypeConfiguration<WorkflowStepDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowStepDefinition> builder)
    {
        builder.ToTable("WorkflowStepDefinitions", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.StepOrder).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(256).IsRequired();
        builder.Property(s => s.ApprovalMode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.MinApprovalsRequired).IsRequired();
        builder.Property(s => s.ApproverSourceType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.ApproverRoleCode).HasMaxLength(100);
        builder.Property(s => s.SlaHours);
        builder.Property(s => s.ConditionJson).HasColumnType("jsonb");
        builder.Property(s => s.ConditionEffect).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        // The WorkflowDefinition <-> WorkflowStepDefinition relationship itself is configured once, from
        // the parent side, in WorkflowDefinitionConfiguration.
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.ApproverUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.WorkflowDefinitionId);
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
