using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class CurrencyRevaluationEntryConfiguration : IEntityTypeConfiguration<CurrencyRevaluationEntry>
{
    public void Configure(EntityTypeBuilder<CurrencyRevaluationEntry> builder)
    {
        builder.ToTable("CurrencyRevaluationEntries", "billing");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(e => e.PeriodEndDate).IsRequired();
        builder.Property(e => e.ForeignBalance).HasPrecision(18, 4).IsRequired();
        builder.Property(e => e.RateUsed).HasPrecision(18, 6).IsRequired();
        builder.Property(e => e.AdjustmentAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(e => e.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);

        // One run per account, currency, period end and company (the handler also refuses a repeat whole-account run,
        // which a unique index cannot, since a null company never collides).
        builder.HasIndex(e => new { e.AccountId, e.CurrencyCode, e.PeriodEndDate, e.CompanyId }).IsUnique();
    }
}
