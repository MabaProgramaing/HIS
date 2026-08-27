using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CustomerPaymentRefundConfiguration : IEntityTypeConfiguration<CustomerPaymentRefund>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentRefund> builder)
    {
        builder.ToTable("CustomerPaymentRefunds", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.CustomerPaymentId).IsRequired();
        builder.Property(r => r.CashAccountId).IsRequired();
        builder.Property(r => r.Amount).HasPrecision(18, 4).IsRequired();

        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.CashAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.CustomerPaymentId);
    }
}
