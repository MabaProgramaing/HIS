using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowAuditEventConfiguration : IEntityTypeConfiguration<WorkflowAuditEvent>
{
    public void Configure(EntityTypeBuilder<WorkflowAuditEvent> builder)
    {
        builder.ToTable("WorkflowAuditEvents", "workflow");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.WorkflowInstanceId).IsRequired();
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.StepKey).HasMaxLength(100);
        builder.Property(e => e.Details).HasMaxLength(2000);
        builder.Property(e => e.OccurredAt).IsRequired();

        builder.HasOne<WorkflowInstance>().WithMany()
            .HasForeignKey(e => e.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.WorkflowInstanceId, e.OccurredAt });
        builder.HasIndex(e => e.CorrelationId);
    }
}
