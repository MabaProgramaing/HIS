using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PurchaseRequisitionConfiguration : IEntityTypeConfiguration<PurchaseRequisition>
{
    public void Configure(EntityTypeBuilder<PurchaseRequisition> builder)
    {
        builder.ToTable("PurchaseRequisitions", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.FacilityId).IsRequired();
        builder.Property(r => r.DepartmentWarehouseId).IsRequired();
        builder.Property(r => r.RequestorId).IsRequired();
        builder.Property(r => r.BusinessPurpose).HasMaxLength(2000);
        builder.Property(r => r.Priority).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.HasControlledItem).IsRequired();
        builder.Property(r => r.ApprovalNote).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.PurchaseRequisitionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.DepartmentWarehouseId);
    }
}

public sealed class PurchaseRequisitionLineConfiguration : IEntityTypeConfiguration<PurchaseRequisitionLine>
{
    public void Configure(EntityTypeBuilder<PurchaseRequisitionLine> builder)
    {
        builder.ToTable("PurchaseRequisitionLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.PurchaseRequisitionId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.RequestedUomId).IsRequired();
        builder.Property(l => l.EstimatedUnitCost).HasPrecision(18, 4);
        builder.Property(l => l.Justification).HasMaxLength(1000);
        builder.Property(l => l.Urgency).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.SpecNotes).HasMaxLength(1000);
        builder.Property(l => l.CostCenterRef).HasMaxLength(64);
        builder.Property(l => l.BudgetRef).HasMaxLength(64);
        builder.Property(l => l.LineStatus).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasIndex(l => l.ItemId);
    }
}
