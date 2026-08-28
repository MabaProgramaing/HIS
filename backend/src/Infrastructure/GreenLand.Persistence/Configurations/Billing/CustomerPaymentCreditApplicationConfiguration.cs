using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerPaymentCreditApplicationConfiguration : IEntityTypeConfiguration<CustomerPaymentCreditApplication>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentCreditApplication> builder)
    {
        builder.ToTable("CustomerPaymentCreditApplications", "billing");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.CustomerPaymentId).IsRequired();
        builder.Property(a => a.SalesInvoiceId).IsRequired();
        builder.Property(a => a.Amount).HasPrecision(18, 4).IsRequired();

        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(a => a.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.CustomerPaymentId);
        builder.HasIndex(a => a.SalesInvoiceId);
    }
}
