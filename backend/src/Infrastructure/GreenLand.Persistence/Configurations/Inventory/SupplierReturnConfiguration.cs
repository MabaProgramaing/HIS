using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class SupplierReturnConfiguration : IEntityTypeConfiguration<SupplierReturn>
{
    public void Configure(EntityTypeBuilder<SupplierReturn> builder)
    {
        builder.ToTable("SupplierReturns", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.SupplierId).IsRequired();
        builder.Property(r => r.WarehouseId).IsRequired();
        builder.Property(r => r.Reason).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.ReferenceNumber).HasMaxLength(64);
        builder.Property(r => r.Notes).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(r => r.SourceGoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(r => r.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QualityInspection>().WithMany().HasForeignKey(r => r.QualityInspectionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Lines)
            .WithOne()
            .HasForeignKey(l => l.SupplierReturnId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(r => r.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.SupplierId);
        builder.HasIndex(r => r.SourceGoodsReceiptId);
        builder.HasIndex(r => r.Status);
    }
}

public sealed class SupplierReturnLineConfiguration : IEntityTypeConfiguration<SupplierReturnLine>
{
    public void Configure(EntityTypeBuilder<SupplierReturnLine> builder)
    {
        builder.ToTable("SupplierReturnLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.SupplierReturnId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.FromStatus).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.LotNumber).HasMaxLength(64);
        builder.Property(l => l.UnitCost).HasPrecision(18, 4);
        builder.Property(l => l.ConditionNote).HasMaxLength(512);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockSerial>().WithMany().HasForeignKey(l => l.StockSerialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.SupplierReturnId);
    }
}
