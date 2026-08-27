using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowEscalationEventConfiguration : IEntityTypeConfiguration<WorkflowEscalationEvent>
{
    public void Configure(EntityTypeBuilder<WorkflowEscalationEvent> builder)
    {
        builder.ToTable("WorkflowEscalationEvents", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EscalatedAt).IsRequired();
        builder.Property(e => e.Reason).HasMaxLength(1000).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowStepInstance>().WithMany().HasForeignKey(e => e.WorkflowStepInstanceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.WorkflowStepInstanceId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
