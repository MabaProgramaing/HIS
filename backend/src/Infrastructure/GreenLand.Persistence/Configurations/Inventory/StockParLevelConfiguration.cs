using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class StockParLevelConfiguration : IEntityTypeConfiguration<StockParLevel>
{
    public void Configure(EntityTypeBuilder<StockParLevel> builder)
    {
        builder.ToTable("StockParLevels", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.ItemId).IsRequired();
        builder.Property(p => p.WarehouseId).IsRequired();
        builder.Property(p => p.Method).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(p => p.ReorderPoint).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.ParQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(p => p.SafetyStock).HasPrecision(18, 4);
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.Notes).HasMaxLength(512);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(p => p.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(p => p.LocationId).OnDelete(DeleteBehavior.Restrict);

        // One par level per item per place. Two competing levels for the same shelf is a data bug that
        // silently halves or doubles replenishment depending on which one a query happens to read.
        builder.HasIndex(p => new { p.ItemId, p.WarehouseId, p.LocationId }).IsUnique();
        builder.HasIndex(p => p.Method);
    }
}

public sealed class KanbanBinConfiguration : IEntityTypeConfiguration<KanbanBin>
{
    public void Configure(EntityTypeBuilder<KanbanBin> builder)
    {
        builder.ToTable("KanbanBins", "inventory");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.StockParLevelId).IsRequired();
        builder.Property(b => b.ItemId).IsRequired();
        builder.Property(b => b.WarehouseId).IsRequired();
        builder.Property(b => b.BinCode).HasMaxLength(32).IsRequired();
        builder.Property(b => b.BinQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(b => b.State).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<StockParLevel>().WithMany().HasForeignKey(b => b.StockParLevelId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Item>().WithMany().HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(b => b.LocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.WarehouseId, b.BinCode }).IsUnique();
        builder.HasIndex(b => b.State);
        builder.HasIndex(b => b.StockParLevelId);
    }
}
