using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class PickingStrategyPolicyConfiguration : IEntityTypeConfiguration<PickingStrategyPolicy>
{
    public void Configure(EntityTypeBuilder<PickingStrategyPolicy> builder)
    {
        builder.ToTable("PickingStrategyPolicies", "inventory");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Strategy).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.BlockBelowMinimumShelfLife).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.Notes).HasMaxLength(512);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<ItemCategory>().WithMany().HasForeignKey(p => p.ItemCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        // One active policy per scope: two policies with identical scope would make the winner
        // arbitrary, and picking strategy is not something to leave to insertion order.
        builder.HasIndex(p => new { p.ItemCategoryId, p.WarehouseId, p.FacilityId })
            .IsUnique()
            .HasFilter("\"IsActive\" = true");
    }
}
