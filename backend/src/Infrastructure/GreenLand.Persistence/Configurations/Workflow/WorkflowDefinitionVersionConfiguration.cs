using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowDefinitionVersionConfiguration : IEntityTypeConfiguration<WorkflowDefinitionVersion>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinitionVersion> builder)
    {
        builder.ToTable("WorkflowDefinitionVersions", "workflow");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.WorkflowDefinitionId).IsRequired();
        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(v => v.StepsJson).IsRequired();
        builder.Property(v => v.ChangeReason).HasMaxLength(500);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<WorkflowDefinition>().WithMany()
            .HasForeignKey(v => v.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(v => v.PublishedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.WorkflowDefinitionId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => new { v.WorkflowDefinitionId, v.Status });
        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
