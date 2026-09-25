using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ToTable("GoodsReceiptLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.GoodsReceiptId).IsRequired();
        builder.Property(l => l.PurchaseOrderLineId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BonusQuantity).HasPrecision(18, 4);
        builder.Property(l => l.UnitCost).HasPrecision(18, 4);
        builder.Property(l => l.LandedCostPerUnit).HasPrecision(18, 6).IsRequired();
        builder.Ignore(l => l.LandedUnitCost);
        builder.Property(l => l.LotNumber).HasMaxLength(64);
        builder.Property(l => l.CountryOfOrigin).HasMaxLength(64);
        builder.Property(l => l.ReceivedIntoStatus).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(l => l.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(l => l.ManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.GoodsReceiptId);
        builder.HasIndex(l => l.PurchaseOrderLineId);
    }
}
