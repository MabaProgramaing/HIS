using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PurchaseInvoiceReferenceConfiguration : IEntityTypeConfiguration<PurchaseInvoiceReference>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoiceReference> builder)
    {
        builder.ToTable("PurchaseInvoiceReferences", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PurchaseOrderId).IsRequired();
        builder.Property(r => r.SupplierInvoiceNumber).HasMaxLength(64).IsRequired();
        builder.Property(r => r.InvoiceDate).IsRequired();
        builder.Property(r => r.InvoicedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.InvoicedAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.Currency).HasMaxLength(3);
        builder.Property(r => r.QuantityTolerance).HasPrecision(5, 4).IsRequired();
        builder.Property(r => r.PriceTolerance).HasPrecision(5, 4).IsRequired();
        builder.Property(r => r.MatchStatus).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Notes).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(r => r.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(r => r.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.PurchaseOrderId);
        builder.HasIndex(r => r.MatchStatus);

        // One reference per supplier invoice per order: the same invoice captured twice would be
        // double-counted by the match.
        builder.HasIndex(r => new { r.PurchaseOrderId, r.SupplierInvoiceNumber }).IsUnique();
    }
}
