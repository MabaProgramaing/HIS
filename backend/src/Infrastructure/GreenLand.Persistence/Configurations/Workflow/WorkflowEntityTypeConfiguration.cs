using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Workflow;

public sealed class WorkflowEntityTypeConfiguration : IEntityTypeConfiguration<WorkflowEntityType>
{
    public void Configure(EntityTypeBuilder<WorkflowEntityType> builder)
    {
        builder.ToTable("WorkflowEntityTypes", "workflow");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.SourceModule).IsRequired().HasMaxLength(50);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(100);
        builder.Property(t => t.DisplayName).IsRequired().HasMaxLength(200);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => new { t.SourceModule, t.Code }).IsUnique();
        builder.HasIndex(t => t.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
