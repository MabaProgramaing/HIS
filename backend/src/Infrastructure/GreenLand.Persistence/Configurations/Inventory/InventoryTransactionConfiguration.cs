using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ToTable("InventoryTransactions", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.ItemId).IsRequired();
        builder.Property(t => t.WarehouseId).IsRequired();
        builder.Property(t => t.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.ReferenceNumber).HasMaxLength(64);
        builder.Property(t => t.ReasonCode).HasMaxLength(64);
        builder.Property(t => t.LotNumber).HasMaxLength(100);
        builder.Property(t => t.StockLotId);
        builder.Property(t => t.StockSerialId);
        builder.Property(t => t.StockStatus).HasConversion<string>().HasMaxLength(20).IsRequired()
            .HasDefaultValue(GreenLand.Domain.Entities.Inventory.StockStatus.Available);
        builder.Property(t => t.ExpiryDate);

        // Nullable by design: rows posted before costing existed, and items never received at a
        // recorded price, carry no cost. Null means "not known" -- a report must not read it as zero.
        builder.Property(t => t.UnitCost).HasPrecision(18, 6);
        builder.Property(t => t.TotalCost).HasPrecision(18, 4);
        builder.Property(t => t.CostMethod).HasConversion<string>().HasMaxLength(24);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(t => t.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(t => t.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany()
            .HasForeignKey(t => t.ReversalOfTransactionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(t => t.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => new { t.ItemId, t.WarehouseId });
        builder.HasIndex(t => t.CreatedAt);
        builder.HasIndex(t => t.DestinationWarehouseId);
        builder.HasIndex(t => t.StockLotId);
        builder.HasIndex(t => t.StockSerialId);
    }
}
