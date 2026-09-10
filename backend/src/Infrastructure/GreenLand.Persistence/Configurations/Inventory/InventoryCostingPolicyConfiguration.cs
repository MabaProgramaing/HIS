using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryCostingPolicyConfiguration : IEntityTypeConfiguration<InventoryCostingPolicy>
{
    public void Configure(EntityTypeBuilder<InventoryCostingPolicy> builder)
    {
        builder.ToTable("InventoryCostingPolicies", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Method).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasIndex(p => new { p.ItemCategoryId, p.WarehouseId, p.FacilityId }).IsUnique();

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}
