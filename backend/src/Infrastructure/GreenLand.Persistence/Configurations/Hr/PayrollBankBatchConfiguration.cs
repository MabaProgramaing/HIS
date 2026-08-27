using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PayrollBankBatchConfiguration : IEntityTypeConfiguration<PayrollBankBatch>
{
    public void Configure(EntityTypeBuilder<PayrollBankBatch> builder)
    {
        builder.ToTable("PayrollBankBatches", "hr");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.BatchNumber).HasMaxLength(50).IsRequired();
        builder.Property(b => b.BankName).HasMaxLength(200);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(b => b.GeneratedAt).IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<PayrollRun>().WithMany().HasForeignKey(b => b.PayrollRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FacilityBankAccount>().WithMany().HasForeignKey(b => b.FacilityBankAccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.BatchNumber).IsUnique();
        builder.HasIndex(b => b.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
