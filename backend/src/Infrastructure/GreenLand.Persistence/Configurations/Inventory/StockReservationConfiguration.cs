using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("StockReservations", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.ItemId).IsRequired();
        builder.Property(r => r.WarehouseId).IsRequired();
        builder.Property(r => r.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.ConsumedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Strength).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.SourceReferenceType).HasMaxLength(64);
        builder.Property(r => r.Notes).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(r => r.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(r => r.LocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.Number).IsUnique();

        // The availability check and the expiry sweep both filter on active reservations for an
        // item/warehouse, which is the hot path this covers.
        builder.HasIndex(r => new { r.ItemId, r.WarehouseId, r.Status });
        builder.HasIndex(r => r.ExpiresAt);
        builder.HasIndex(r => r.SourceReferenceId);
    }
}
