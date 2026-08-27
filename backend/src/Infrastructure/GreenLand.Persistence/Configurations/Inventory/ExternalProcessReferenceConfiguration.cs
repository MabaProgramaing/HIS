using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ExternalProcessReferenceConfiguration : IEntityTypeConfiguration<ExternalProcessReference>
{
    public void Configure(EntityTypeBuilder<ExternalProcessReference> builder)
    {
        builder.ToTable("ExternalProcessReferences", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.InventoryEntityType).HasMaxLength(100).IsRequired();
        builder.Property(r => r.InventoryEntityId).IsRequired();
        builder.Property(r => r.ProcessCode).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.LinkedAt).IsRequired();
        builder.Property(r => r.OutcomeReason).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasIndex(r => new { r.InventoryEntityType, r.InventoryEntityId });
        builder.HasIndex(r => r.WorkflowInstanceId);
    }
}
