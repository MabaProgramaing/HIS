using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class LandedCostAllocationConfiguration : IEntityTypeConfiguration<LandedCostAllocation>
{
    public void Configure(EntityTypeBuilder<LandedCostAllocation> builder)
    {
        builder.ToTable("LandedCostAllocations", "billing");

        builder.HasKey(a => a.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.CompanyId);

        builder.Property(a => a.Number).HasMaxLength(64).IsRequired();
        builder.Property(a => a.AllocationDate).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(1000);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Ignore(a => a.ChargeTotal);
        builder.Ignore(a => a.TaxTotal);
        builder.Ignore(a => a.CostTotal);
        builder.Ignore(a => a.InventoryCostTotal);
        builder.Ignore(a => a.ExpenseTotal);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(a => a.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(a => a.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.ReversalJournalEntryId);

        builder.HasMany(a => a.ReceiptLines).WithOne().HasForeignKey(l => l.LandedCostAllocationId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(a => a.ReceiptLines).HasField("_receiptLines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(a => a.Charges).WithOne().HasForeignKey(c => c.LandedCostAllocationId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(a => a.Charges).HasField("_charges").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(a => a.Number).IsUnique();
        builder.HasIndex(a => new { a.Status, a.AllocationDate });
    }
}

public sealed class LandedCostReceiptLineConfiguration : IEntityTypeConfiguration<LandedCostReceiptLine>
{
    public void Configure(EntityTypeBuilder<LandedCostReceiptLine> builder)
    {
        builder.ToTable("LandedCostReceiptLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnitCost).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.WeightKg).HasPrecision(18, 4);
        builder.Property(l => l.VolumeCubicMetres).HasPrecision(18, 4);
        builder.Property(l => l.CustomFactor).HasPrecision(18, 4);
        builder.Property(l => l.AllocatedAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CapitalizedAmount).HasPrecision(18, 4).IsRequired();
        builder.Ignore(l => l.ReceiptValue);
        builder.Ignore(l => l.ConsumedAmount);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GoodsReceiptLine>().WithMany().HasForeignKey(l => l.GoodsReceiptLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(l => l.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.LandedCostAllocationId, l.GoodsReceiptLineId }).IsUnique();

        // "Which landed costs touched this receipt" is the question the goods receipt side asks.
        builder.HasIndex(l => l.GoodsReceiptId);
        builder.HasIndex(l => l.GoodsReceiptLineId);
        builder.HasIndex(l => l.ItemId);
        builder.HasIndex(l => l.WarehouseId);
    }
}

public sealed class LandedCostChargeConfiguration : IEntityTypeConfiguration<LandedCostCharge>
{
    public void Configure(EntityTypeBuilder<LandedCostCharge> builder)
    {
        builder.ToTable("LandedCostCharges", "billing");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.LineNumber).IsRequired();
        builder.Property(c => c.ChargeType).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.Treatment).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.AllocationBasis).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.Payee).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(c => c.Reference).HasMaxLength(64);
        builder.Property(c => c.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.CurrencyCode).HasMaxLength(3);
        builder.Property(c => c.DocumentAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.ExchangeRate).HasPrecision(18, 8).IsRequired().HasDefaultValue(1m);
        builder.Property(c => c.ExchangeRateSource).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.TaxRate).HasPrecision(9, 4).IsRequired();
        builder.Property(c => c.TaxAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(c => c.IsTaxRecoverable).IsRequired();
        builder.Ignore(c => c.IsTaxable);
        builder.Ignore(c => c.CostAmount);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<GreenLand.Domain.Entities.Billing.Supplier>().WithMany().HasForeignKey(c => c.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(c => c.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(c => c.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.LandedCostAllocationId, c.LineNumber }).IsUnique();
        builder.HasIndex(c => c.SupplierId);
        builder.HasOne<PurchaseInvoice>().WithMany().HasForeignKey(c => c.PurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.PurchaseInvoiceId);
        builder.HasIndex(c => c.TaxCodeId);
        builder.HasIndex(c => c.ExpenseAccountId);
    }
}
