using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryAdjustmentConfiguration : IEntityTypeConfiguration<InventoryAdjustment>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustment> builder)
    {
        builder.ToTable("InventoryAdjustments", "inventory");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Number).HasMaxLength(32).IsRequired();
        builder.Property(a => a.WarehouseId).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(a => a.Note).HasMaxLength(2000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasMany(a => a.Lines).WithOne().HasForeignKey("InventoryAdjustmentId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(a => a.Number).IsUnique();
        builder.HasIndex(a => a.Status);
    }
}

public sealed class InventoryAdjustmentLineConfiguration : IEntityTypeConfiguration<InventoryAdjustmentLine>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustmentLine> builder)
    {
        builder.ToTable("InventoryAdjustmentLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.StockStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.BeforeQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.AfterQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ReasonCode).HasMaxLength(64).IsRequired();
        builder.Property(l => l.ValueImpact).HasPrecision(18, 4);
        builder.Property(l => l.Note).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();
    }
}
