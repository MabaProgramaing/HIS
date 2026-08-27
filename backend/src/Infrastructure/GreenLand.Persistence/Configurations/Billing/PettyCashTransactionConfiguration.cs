using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class PettyCashTransactionConfiguration : IEntityTypeConfiguration<PettyCashTransaction>
{
    public void Configure(EntityTypeBuilder<PettyCashTransaction> builder)
    {
        builder.ToTable("PettyCashTransactions", "billing");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Number).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Type).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(t => t.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(1000);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasOne<PettyCashFund>().WithMany().HasForeignKey(t => t.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.CounterpartyAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JournalEntry>().WithMany().HasForeignKey(t => t.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PettyCashTransaction>().WithMany()
            .HasForeignKey(t => t.ReplenishmentTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.Number).IsUnique();
        builder.HasIndex(t => new { t.FundId, t.TransactionDate });
    }
}
