using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("StockBalances", "inventory");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.ItemId).IsRequired();
        builder.Property(b => b.WarehouseId).IsRequired();
        builder.Property(b => b.StockStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(b => b.QuantityOnHand).HasPrecision(18, 4).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        // Nullable Guid columns can't be part of a plain unique index in Postgres in a way EF maps
        // cleanly with NULLs — use a filtered/covering pattern: the key tuple is unique per row and
        // the resolver upserts on it. A regular index supports the lookup.
        builder.HasIndex(b => new { b.ItemId, b.WarehouseId, b.LocationId, b.StockLotId, b.StockStatus }).IsUnique();
        builder.HasIndex(b => new { b.WarehouseId, b.StockStatus });
    }
}
