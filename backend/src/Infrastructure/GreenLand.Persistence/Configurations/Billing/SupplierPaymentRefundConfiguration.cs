using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class SupplierPaymentRefundConfiguration : IEntityTypeConfiguration<SupplierPaymentRefund>
{
    public void Configure(EntityTypeBuilder<SupplierPaymentRefund> builder)
    {
        builder.ToTable("SupplierPaymentRefunds", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.SupplierPaymentId).IsRequired();
        builder.Property(r => r.CashAccountId).IsRequired();
        builder.Property(r => r.Amount).HasPrecision(18, 4).IsRequired();

        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.CashAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.SupplierPaymentId);
    }
}
