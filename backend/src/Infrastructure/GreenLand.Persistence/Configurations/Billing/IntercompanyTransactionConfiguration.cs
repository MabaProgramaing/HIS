using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class IntercompanyTransactionConfiguration : IEntityTypeConfiguration<IntercompanyTransaction>
{
    public void Configure(EntityTypeBuilder<IntercompanyTransaction> builder)
    {
        builder.ToTable("IntercompanyTransactions", "billing");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Number).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(1000);
        builder.Ignore(t => t.IsSettlement);
        builder.Ignore(t => t.IsTrading);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<Company>().WithMany().HasForeignKey(t => t.FromCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(t => t.ToCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(t => t.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.FromAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.ToAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.DueFromAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.DueToAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(t => t.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(t => t.VoidJournalEntryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.Number).IsUnique();
        builder.HasIndex(t => t.FromCompanyId);
        builder.HasIndex(t => t.ToCompanyId);
        builder.HasIndex(t => t.FiscalPeriodId);
    }
}
