using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ReceiptTolerancePolicyConfiguration : IEntityTypeConfiguration<ReceiptTolerancePolicy>
{
    public void Configure(EntityTypeBuilder<ReceiptTolerancePolicy> builder)
    {
        builder.ToTable("ReceiptTolerancePolicies", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.OverReceiptPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(p => p.UnderReceiptPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => new { p.ItemCategoryId, p.SupplierId, p.FacilityId }).IsUnique();

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}
