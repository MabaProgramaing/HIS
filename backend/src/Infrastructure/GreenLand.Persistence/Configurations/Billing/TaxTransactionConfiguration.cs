using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class TaxTransactionConfiguration : IEntityTypeConfiguration<TaxTransaction>
{
    public void Configure(EntityTypeBuilder<TaxTransaction> builder)
    {
        builder.ToTable("TaxTransactions", "billing");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Direction).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(t => t.TaxableAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.RateApplied).HasPrecision(9, 4).IsRequired();
        builder.Property(t => t.TaxAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(1000);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<TaxCode>().WithMany().HasForeignKey(t => t.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(t => t.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(t => t.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => t.CompanyId);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.TaxAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaxTransaction>().WithMany().HasForeignKey(t => t.ReversesTaxTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}
