using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("GoodsReceipts", "inventory");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Number).HasMaxLength(32).IsRequired();
        builder.Property(g => g.PurchaseOrderId).IsRequired();
        builder.Property(g => g.ReceivedAt).IsRequired();
        builder.Property(g => g.ReferenceNumber).HasMaxLength(64);
        builder.Property(g => g.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(g => g.DeliveryNoteNumber).HasMaxLength(64);
        builder.Property(g => g.InvoiceReference).HasMaxLength(64);
        builder.Property(g => g.AdvanceShippingNoticeId);
        builder.Property(g => g.WarehouseId).IsRequired();
        builder.Property(g => g.PackageCondition).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(g => g.PackageConditionNote).HasMaxLength(512);
        builder.Property(g => g.RecordedTemperatureCelsius).HasPrecision(9, 2);
        builder.Property(g => g.Notes).HasMaxLength(1024);

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(g => g.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(g => g.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(g => g.ReceivingLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(g => g.Lines)
            .WithOne()
            .HasForeignKey(l => l.GoodsReceiptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(g => g.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(g => g.Discrepancies)
            .WithOne()
            .HasForeignKey(d => d.GoodsReceiptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(g => g.Discrepancies)
            .HasField("_discrepancies")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(g => g.Number).IsUnique();
        builder.HasIndex(g => g.PurchaseOrderId);
        builder.HasIndex(g => g.Status);
        builder.HasIndex(g => g.AdvanceShippingNoticeId).HasFilter("\"AdvanceShippingNoticeId\" IS NOT NULL");
    }
}
