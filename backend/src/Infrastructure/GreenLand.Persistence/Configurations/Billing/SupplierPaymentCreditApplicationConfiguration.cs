using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SupplierPaymentCreditApplicationConfiguration : IEntityTypeConfiguration<SupplierPaymentCreditApplication>
{
    public void Configure(EntityTypeBuilder<SupplierPaymentCreditApplication> builder)
    {
        builder.ToTable("SupplierPaymentCreditApplications", "billing");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.SupplierPaymentId).IsRequired();
        builder.Property(a => a.PurchaseInvoiceId).IsRequired();
        builder.Property(a => a.Amount).HasPrecision(18, 4).IsRequired();

        builder.HasOne<PurchaseInvoice>().WithMany().HasForeignKey(a => a.PurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.SupplierPaymentId);
        builder.HasIndex(a => a.PurchaseInvoiceId);
    }
}
