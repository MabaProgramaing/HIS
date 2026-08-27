using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.ToTable("PlatformWorkflowInstances", "workflow");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.WorkflowDefinitionId).IsRequired();
        builder.Property(i => i.WorkflowDefinitionVersionId).IsRequired();
        builder.Property(i => i.DefinitionCode).IsRequired().HasMaxLength(100);
        builder.Property(i => i.SourceModule).IsRequired().HasMaxLength(50);
        builder.Property(i => i.SourceEntityType).IsRequired().HasMaxLength(100);
        builder.Property(i => i.SourceEntityId).IsRequired().HasMaxLength(100);
        builder.Property(i => i.BusinessKey).IsRequired().HasMaxLength(200);
        builder.Property(i => i.ActiveBusinessKey).HasMaxLength(500);
        builder.Property(i => i.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(i => i.CurrentStepKey).HasMaxLength(100);
        builder.Property(i => i.ContextJson).IsRequired();
        builder.Property(i => i.TerminalReason).HasMaxLength(1000);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowDefinition>().WithMany()
            .HasForeignKey(i => i.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkflowDefinitionVersion>().WithMany()
            .HasForeignKey(i => i.WorkflowDefinitionVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(i => i.InitiatorId).OnDelete(DeleteBehavior.Restrict);

        // Duplicate-trigger protection (spec §11): one active instance per business key.
        builder.HasIndex(i => i.ActiveBusinessKey).IsUnique();
        builder.HasIndex(i => new { i.DefinitionCode, i.Status });
        builder.HasIndex(i => new { i.SourceModule, i.SourceEntityType, i.SourceEntityId });
        builder.HasIndex(i => i.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
