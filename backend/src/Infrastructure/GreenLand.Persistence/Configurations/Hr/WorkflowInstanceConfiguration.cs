using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.ToTable("WorkflowInstances", "hr");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(i => i.ContextDataJson).HasColumnType("jsonb").IsRequired();
        builder.Property(i => i.StartedAt).IsRequired();
        builder.Property(i => i.RejectionReason).HasMaxLength(1000);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowDefinition>().WithMany().HasForeignKey(i => i.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(i => i.RequesterEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowStepDefinition>().WithMany().HasForeignKey(i => i.CurrentStepDefinitionId).OnDelete(DeleteBehavior.Restrict);

        // The one index StartAsync/DecideAsync actually query by: "the running instance for this entity".
        builder.HasIndex(i => new { i.EntityType, i.EntityId });
        builder.HasIndex(i => i.Status);
        builder.HasIndex(i => i.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
