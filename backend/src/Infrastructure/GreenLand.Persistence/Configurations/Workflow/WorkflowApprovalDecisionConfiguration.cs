using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowApprovalDecisionConfiguration : IEntityTypeConfiguration<WorkflowApprovalDecision>
{
    public void Configure(EntityTypeBuilder<WorkflowApprovalDecision> builder)
    {
        builder.ToTable("WorkflowApprovalDecisions", "workflow");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.WorkflowTaskId).IsRequired();
        builder.Property(d => d.WorkflowInstanceId).IsRequired();
        builder.Property(d => d.StepKey).IsRequired().HasMaxLength(100);
        builder.Property(d => d.Decision).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.Comment).HasMaxLength(2000);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowTask>().WithMany()
            .HasForeignKey(d => d.WorkflowTaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(d => d.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.ActorId).OnDelete(DeleteBehavior.Restrict);

        // Structural duplicate-decision protection: one decision per task (spec §16, AC-09).
        builder.HasIndex(d => d.WorkflowTaskId).IsUnique();
        builder.HasIndex(d => d.WorkflowInstanceId);
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
