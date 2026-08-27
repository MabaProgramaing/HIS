using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowStepDecisionConfiguration : IEntityTypeConfiguration<WorkflowStepDecision>
{
    public void Configure(EntityTypeBuilder<WorkflowStepDecision> builder)
    {
        builder.ToTable("WorkflowStepDecisions", "hr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Decision).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(d => d.Comments).HasMaxLength(1000);
        builder.Property(d => d.DecidedAt).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowStepInstance>().WithMany().HasForeignKey(d => d.WorkflowStepInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(d => d.ApproverEmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.WorkflowStepInstanceId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
