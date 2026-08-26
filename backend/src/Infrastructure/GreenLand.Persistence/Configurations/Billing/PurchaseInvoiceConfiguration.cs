using GreenLand.Domain.Entities.Billing;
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
        builder.Property(i => i.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.AmountPaid).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.AmountCredited).HasPrecision(18, 4).IsRequired();
        builder.Property(i => i.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Ignore(i => i.Balance);

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<Supplier>().WithMany().HasForeignKey(i => i.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.PayableAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(i => i.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.Number).IsUnique();
        builder.HasIndex(i => i.SupplierId);
        builder.HasIndex(i => i.FiscalPeriodId);
    }
}
