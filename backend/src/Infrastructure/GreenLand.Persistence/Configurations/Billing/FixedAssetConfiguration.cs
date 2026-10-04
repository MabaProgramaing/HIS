using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class FixedAssetConfiguration : IEntityTypeConfiguration<FixedAsset>
{
    public void Configure(EntityTypeBuilder<FixedAsset> builder)
    {
        builder.ToTable("FixedAssets", "billing");

        builder.HasKey(a => a.Id);
        builder.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.CompanyId);

        builder.Property(a => a.Code).HasMaxLength(32).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(200).IsRequired();
        builder.Property(a => a.SerialNumber).HasMaxLength(100);
        builder.Property(a => a.AcquisitionDate).IsRequired();
        builder.Property(a => a.AcquisitionCost).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.ResidualValue).HasPrecision(18, 4).IsRequired();
        builder.Property(a => a.DepreciationMethod).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.DepreciationStartDate).IsRequired();
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Ignore(a => a.MonthlyDepreciationAmount);
        builder.Property(a => a.TotalExpectedUnits).HasPrecision(18, 4);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Account>().WithMany().HasForeignKey(a => a.AssetAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(a => a.AccumulatedDepreciationAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Account>().WithMany().HasForeignKey(a => a.DepreciationExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(a => a.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssetCategory>().WithMany().HasForeignKey(a => a.AssetCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssetClass>().WithMany().HasForeignKey(a => a.AssetClassId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FixedAsset>().WithMany().HasForeignKey(a => a.SplitFromFixedAssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FixedAsset>().WithMany().HasForeignKey(a => a.MergedIntoFixedAssetId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.Code).IsUnique();
        builder.HasIndex(a => a.AssetCategoryId);
        builder.HasIndex(a => a.AssetClassId);
    }
}
