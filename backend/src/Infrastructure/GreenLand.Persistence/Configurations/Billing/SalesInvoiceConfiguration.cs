using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SalesInvoiceConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> builder)
    {
        builder.ToTable("SalesInvoices", "billing");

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

        builder.HasOne<Customer>().WithMany().HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.ReceivableAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.TaxAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Salesperson>().WithMany().HasForeignKey(i => i.SalespersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contract>().WithMany().HasForeignKey(i => i.ContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiscountRuleSet>().WithMany().HasForeignKey(i => i.DiscountRuleSetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesOrder>().WithMany().HasForeignKey(i => i.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DeliveryNote>().WithMany().HasForeignKey(i => i.DeliveryNoteId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.HeaderDiscountType).HasConversion<string>().HasMaxLength(16);
        builder.Property(i => i.HeaderDiscountValue).HasPrecision(18, 4).IsRequired();

        builder.HasMany(i => i.Lines)
            .WithOne()
            .HasForeignKey(l => l.SalesInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(i => i.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(i => i.Number).IsUnique();
        builder.HasIndex(i => i.CustomerId);
        builder.HasIndex(i => i.FiscalPeriodId);
        builder.HasIndex(i => i.SalespersonId);
        builder.HasIndex(i => i.SalesOrderId);
        builder.HasIndex(i => i.DeliveryNoteId);
    }
}
