using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

/// <summary>The columns every priced sales document and line table shares -- mapped once so a quotation,
/// order and invoice can never drift apart in precision or constraints.</summary>
internal static class PricedSalesMapping
{
    public static void ConfigureLine<TLine>(EntityTypeBuilder<TLine> builder)
        where TLine : PricedSalesLine
    {
        builder.HasKey(l => l.Id);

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
        builder.HasOne<TaxCode>().WithMany().HasForeignKey(l => l.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxGroup>().WithMany().HasForeignKey(l => l.TaxGroupId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.ItemId);
        builder.HasIndex(l => l.TaxCodeId);
        builder.HasIndex(l => l.TaxGroupId);
    }

    /// <summary>The header columns <see cref="PricedSalesDocument"/> adds.</summary>
    public static void ConfigureDocument<TDocument>(EntityTypeBuilder<TDocument> builder)
        where TDocument : PricedSalesDocument
    {
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Description).HasMaxLength(1000);
        builder.Property(d => d.Subtotal).HasPrecision(18, 4).IsRequired();
        builder.Property(d => d.DiscountTotal).HasPrecision(18, 4).IsRequired();
        builder.Property(d => d.TaxTotal).HasPrecision(18, 4).IsRequired();
        builder.Property(d => d.Total).HasPrecision(18, 4).IsRequired();
        builder.Ignore(d => d.NetTotal);
        builder.Ignore(d => d.PricingDate);
        builder.Property(d => d.HeaderDiscountType).HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.HeaderDiscountValue).HasPrecision(18, 4).IsRequired();
        builder.Property(d => d.CurrencyCode).HasMaxLength(3);
        builder.Property(d => d.ExchangeRate).HasPrecision(18, 8).IsRequired();

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contract>().WithMany().HasForeignKey(d => d.ContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Salesperson>().WithMany().HasForeignKey(d => d.SalespersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRuleSet>().WithMany().HasForeignKey(d => d.DiscountRuleSetId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Company>().WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.CustomerId);
        builder.HasIndex(d => d.CompanyId);
    }
}
