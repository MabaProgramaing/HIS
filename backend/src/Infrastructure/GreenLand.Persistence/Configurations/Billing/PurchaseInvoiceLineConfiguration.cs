using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PurchaseInvoiceLineConfiguration : IEntityTypeConfiguration<PurchaseInvoiceLine>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoiceLine> builder)
    {
        builder.ToTable("PurchaseInvoiceLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.PurchaseInvoiceId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DiscountType).HasConversion<string>().HasMaxLength(16);
        builder.Property(l => l.DiscountValue).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.DiscountAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.NetAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.TaxAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.TaxableAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.LineDiscountAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.ItemDiscountAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.InvoiceDiscountAmount).HasPrecision(18, 4).IsRequired();
        builder.HasOne<DiscountRuleSet>().WithMany().HasForeignKey(l => l.DiscountRuleSetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRule>().WithMany().HasForeignKey(l => l.LineDiscountRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRule>().WithMany().HasForeignKey(l => l.ItemDiscountRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRule>().WithMany().HasForeignKey(l => l.InvoiceDiscountRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(l => l.GrossAmount);
        builder.Ignore(l => l.LineTotal);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(l => l.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxGroup>().WithMany().HasForeignKey(l => l.TaxGroupId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.PurchaseInvoiceId, l.LineNumber }).IsUnique();
        builder.HasIndex(l => l.ItemId);
        builder.HasIndex(l => l.ExpenseAccountId);
        builder.HasIndex(l => l.TaxCodeId);
        builder.HasIndex(l => l.TaxGroupId);
    }
}
