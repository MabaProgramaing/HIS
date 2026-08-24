using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollBankPaymentLineConfiguration : IEntityTypeConfiguration<PayrollBankPaymentLine>
{
    public void Configure(EntityTypeBuilder<PayrollBankPaymentLine> builder)
    {
        builder.ToTable("PayrollBankPaymentLines", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.BankAccountNumberSnapshot).HasMaxLength(64);
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.RejectionReason).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollBankBatch>().WithMany().HasForeignKey(l => l.PayrollBankBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PayrollBankBatchId);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
