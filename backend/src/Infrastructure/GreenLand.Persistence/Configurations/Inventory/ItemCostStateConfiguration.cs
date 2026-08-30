using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ItemCostStateConfiguration : IEntityTypeConfiguration<ItemCostState>
{
    public void Configure(EntityTypeBuilder<ItemCostState> builder)
    {
        builder.ToTable("ItemCostStates", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.WarehouseId).IsRequired();
        builder.Property(c => c.QuantityOnHand).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.AverageUnitCost).HasPrecision(18, 6).IsRequired();
        builder.Property(c => c.TotalValue).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(c => c.LastCostedAt).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        // One running average per item per warehouse -- that pair is the identity of the row, so the
        // database enforces it rather than trusting every caller to look before inserting.
        builder.HasIndex(c => new { c.ItemId, c.WarehouseId }).IsUnique();
    }
}
