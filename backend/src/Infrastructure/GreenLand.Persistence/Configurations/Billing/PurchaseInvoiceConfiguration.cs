using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PurchaseInvoiceConfiguration : IEntityTypeConfiguration<PurchaseInvoice>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoice> builder)
    {
        builder.ToTable("PurchaseInvoices", "billing");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Number).HasMaxLength(64).IsRequired();
        builder.Property(i => i.InvoiceDate).IsRequired();
        builder.Property(i => i.Description).HasMaxLength(1000);
        builder.Property(i => i.Subtotal).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.DiscountTotal).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.TaxTotal).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.Amount).HasPrecision(18, 4).IsRequired();
        builder.Ignore(i => i.NetTotal);
        builder.Property(i => i.AmountPaid).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.AmountCredited).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Ignore(i => i.Balance);

        builder.Property(i => i.CurrencyCode).HasMaxLength(3);
        builder.HasOne<Company>().WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(i => i.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.BranchId);
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.ExchangeRate).HasPrecision(18, 8).IsRequired().HasDefaultValue(1m);
        builder.Property(i => i.ExchangeRateSource).HasConversion<string>().HasMaxLength(32);
        builder.Ignore(i => i.IsForeignCurrency);
        builder.Property(i => i.BaseAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.BaseAmountSettled).HasPrecision(18, 4).IsRequired();
        builder.Ignore(i => i.BaseBalance);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<GreenLand.Domain.Entities.Billing.Supplier>().WithMany().HasForeignKey(i => i.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.PayableAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.TaxAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contract>().WithMany().HasForeignKey(i => i.ContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRuleSet>().WithMany().HasForeignKey(i => i.DiscountRuleSetId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.HeaderDiscountType).HasConversion<string>().HasMaxLength(16);
        builder.Property(i => i.HeaderDiscountValue).HasPrecision(18, 4).IsRequired();

        builder.HasMany(i => i.Lines)
            .WithOne()
            .HasForeignKey(l => l.PurchaseInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(i => i.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Property(i => i.MatchOverrideReason).HasMaxLength(500);
        builder.Property(i => i.MatchOverriddenBy).HasMaxLength(256);
        builder.Property(i => i.SupplierInvoiceNumber).HasMaxLength(64);
        builder.Property(i => i.SupplierInvoiceKey).HasMaxLength(64);

        builder.HasOne<PurchaseInvoiceReference>().WithMany().HasForeignKey(i => i.PurchaseInvoiceReferenceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LandedCostAllocation>().WithMany().HasForeignKey(i => i.LandedCostAllocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.LandedCostAllocationId);

        builder.HasIndex(i => i.Number).IsUnique();
        builder.HasIndex(i => i.SupplierId);
        builder.HasIndex(i => i.FiscalPeriodId);

        // One Billing invoice per Inventory-side three-way-match record -- otherwise two invoices
        // could each independently clear the same receipt's GRNI accrual.
        builder.HasIndex(i => i.PurchaseInvoiceReferenceId).IsUnique().HasFilter("\"PurchaseInvoiceReferenceId\" IS NOT NULL");

        // The same supplier invoice cannot be entered twice (spec §102). A cancelled or voided one has been withdrawn, so
        // the corrected invoice may carry the same number; the handler gives the friendly answer, this stops a race.
        builder.HasIndex(i => new { i.SupplierId, i.SupplierInvoiceKey })
            .IsUnique()
            .HasFilter("\"SupplierInvoiceKey\" IS NOT NULL AND \"Status\" NOT IN ('Cancelled', 'Voided')");
    }
}
