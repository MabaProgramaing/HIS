using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class AdvanceShippingNoticeConfiguration : IEntityTypeConfiguration<AdvanceShippingNotice>
{
    public void Configure(EntityTypeBuilder<AdvanceShippingNotice> builder)
    {
        builder.ToTable("AdvanceShippingNotices", "inventory");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Number).HasMaxLength(32).IsRequired();
        builder.Property(a => a.PurchaseOrderId).IsRequired();
        builder.Property(a => a.SupplierId).IsRequired();
        builder.Property(a => a.WarehouseId).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.ExpectedArrivalDate).IsRequired();
        builder.Property(a => a.CarrierReference).HasMaxLength(64);
        builder.Property(a => a.SupplierReference).HasMaxLength(64);
        builder.Property(a => a.Notes).HasMaxLength(1000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(a => a.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(a => a.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(a => a.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(a => a.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(a => a.Lines)
            .WithOne()
            .HasForeignKey(l => l.AdvanceShippingNoticeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(a => a.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(a => a.Number).IsUnique();
        builder.HasIndex(a => a.PurchaseOrderId);
        // The dock's question is "what is announced and not yet here", per warehouse.
        builder.HasIndex(a => new { a.WarehouseId, a.Status, a.ExpectedArrivalDate });

        builder.HasQueryFilter(a => !a.IsDeleted);
    }
}

public sealed class AdvanceShippingNoticeLineConfiguration : IEntityTypeConfiguration<AdvanceShippingNoticeLine>
{
    public void Configure(EntityTypeBuilder<AdvanceShippingNoticeLine> builder)
    {
        builder.ToTable("AdvanceShippingNoticeLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.AdvanceShippingNoticeId).IsRequired();
        builder.Property(l => l.PurchaseOrderLineId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.AnnouncedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.Sscc).HasMaxLength(18);
        builder.Property(l => l.LotNumber).HasMaxLength(64);

        builder.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(l => l.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        // A pallet is scanned by its SSCC; this is the lookup that turns a scan into an announced line.
        builder.HasIndex(l => l.Sscc).HasFilter("\"Sscc\" IS NOT NULL");
        builder.HasIndex(l => l.PurchaseOrderLineId);
    }
}
