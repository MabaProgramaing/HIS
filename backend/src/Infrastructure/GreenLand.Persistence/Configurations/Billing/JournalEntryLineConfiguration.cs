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
        builder.Property(l => l.ExchangeRate).HasPrecision(18, 8).IsRequired();
        builder.Property(l => l.DebitAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CreditAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BaseCurrencyDebitAmount).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.BaseCurrencyCreditAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(l => l.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProfitCenter>().WithMany().HasForeignKey(l => l.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(l => l.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(l => l.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(l => l.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BusinessUnit>().WithMany().HasForeignKey(l => l.BusinessUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SalesChannel>().WithMany().HasForeignKey(l => l.SalesChannelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Region>().WithMany().HasForeignKey(l => l.RegionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contract>().WithMany().HasForeignKey(l => l.ContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomDimension>().WithMany().HasForeignKey(l => l.CustomDimensionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(l => l.IntercompanyPartnerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.JournalEntryId);
        builder.HasIndex(l => l.AccountId);
        builder.HasIndex(l => l.CostCenterId);
        builder.HasIndex(l => l.ProfitCenterId);
        builder.HasIndex(l => l.CompanyId);
        builder.HasIndex(l => l.BranchId);
        builder.HasIndex(l => l.DepartmentId);
        builder.HasIndex(l => l.ProjectId);
        builder.HasIndex(l => l.BusinessUnitId);
        builder.HasIndex(l => l.EmployeeId);
        builder.HasIndex(l => l.SalesChannelId);
        builder.HasIndex(l => l.RegionId);
        builder.HasIndex(l => l.ContractId);
        builder.HasIndex(l => l.CustomDimensionId);
        builder.HasIndex(l => l.IntercompanyPartnerId);
    }
}
