using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> builder)
    {
        builder.ToTable("JournalEntryLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.JournalEntryId).IsRequired();
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(1000);
        builder.Property(l => l.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(l => l.ExchangeRate).HasPrecision(18, 6).IsRequired();
        builder.Property(l => l.DebitAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CreditAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BaseCurrencyDebitAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BaseCurrencyCreditAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(l => l.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProfitCenter>().WithMany().HasForeignKey(l => l.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.JournalEntryId);
        builder.HasIndex(l => l.AccountId);
        builder.HasIndex(l => l.CostCenterId);
        builder.HasIndex(l => l.ProfitCenterId);
    }
}
