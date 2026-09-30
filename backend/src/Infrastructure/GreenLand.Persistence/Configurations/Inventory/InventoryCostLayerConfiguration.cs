using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryCostLayerConfiguration : IEntityTypeConfiguration<InventoryCostLayer>
{
    public void Configure(EntityTypeBuilder<InventoryCostLayer> builder)
    {
        builder.ToTable("InventoryCostLayers", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.Property(l => l.ReceivedAt).IsRequired();
        builder.Property(l => l.UnitCost).HasPrecision(18, 6).IsRequired();
        builder.Property(l => l.QuantityReceived).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.QuantityRemaining).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CurrencyCode).HasMaxLength(3).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        // The consuming query is always "oldest unexhausted layer for this item in this warehouse".
        builder.HasIndex(l => new { l.ItemId, l.WarehouseId, l.ReceivedAt });

        // A landed cost finds the layer its receipt batch created by this.
        builder.HasOne<GoodsReceiptLine>().WithMany().HasForeignKey(l => l.GoodsReceiptLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => l.GoodsReceiptLineId);

        builder.HasQueryFilter(l => !l.IsDeleted);
    }
}
