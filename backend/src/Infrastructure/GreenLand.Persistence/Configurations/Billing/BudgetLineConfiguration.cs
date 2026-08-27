using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class BudgetLineConfiguration : IEntityTypeConfiguration<BudgetLine>
{
    public void Configure(EntityTypeBuilder<BudgetLine> builder)
    {
        builder.ToTable("BudgetLines", "billing");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.BudgetedAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(l => l.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(l => l.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);

        // Two filtered unique indexes instead of one plain composite index -- Postgres treats NULLs
        // as distinct from each other in a unique index, so a single index on
        // (BudgetId, AccountId, CostCenterId, FiscalPeriodId) would let two lines with the same
        // account/period and no cost center both exist, the same reasoning behind
        // BankStatementLine.MatchedBankTransactionId's own filtered unique index.
        builder.HasIndex(l => new { l.BudgetId, l.AccountId, l.FiscalPeriodId })
            .IsUnique()
            .HasFilter("\"CostCenterId\" IS NULL");

        builder.HasIndex(l => new { l.BudgetId, l.AccountId, l.CostCenterId, l.FiscalPeriodId })
            .IsUnique()
            .HasFilter("\"CostCenterId\" IS NOT NULL");
    }
}
