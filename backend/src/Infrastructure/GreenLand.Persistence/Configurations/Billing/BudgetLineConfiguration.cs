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
        builder.HasOne<Department>().WithMany().HasForeignKey(l => l.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(l => l.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(l => l.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FiscalPeriod>().WithMany().HasForeignKey(l => l.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.CostCenterId);
        builder.HasIndex(l => l.DepartmentId);
        builder.HasIndex(l => l.BranchId);
        builder.HasIndex(l => l.ProjectId);

        // A plain (BudgetId, AccountId, FiscalPeriodId) index for lookups, not a DB-level uniqueness
        // guarantee: with four independent optional scopes (Cost Center, Department, Branch, Project),
        // a NULL-safe unique constraint needs a filtered index per one of the 2^4 null/not-null
        // combinations -- previously two (Cost Center alone had two: null and not-null), now sixteen,
        // for a low-concurrency admin action where the race window is already vanishingly unlikely.
        // AddBudgetLineCommandHandler's own duplicate check (equality across all four scope ids, not
        // just Cost Center) is the real guarantee.
        builder.HasIndex(l => new { l.BudgetId, l.AccountId, l.FiscalPeriodId });
    }
}
