using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryAlertRuleConfiguration : IEntityTypeConfiguration<InventoryAlertRule>
{
    public void Configure(EntityTypeBuilder<InventoryAlertRule> builder)
    {
        builder.ToTable("InventoryAlertRules", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.EventType).HasMaxLength(128).IsRequired();
        builder.Property(r => r.RecipientRoleId).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        // One rule per event type per facility per role. Two identical rules would notify the same
        // people twice for one event.
        builder.HasIndex(r => new { r.EventType, r.FacilityId, r.RecipientRoleId }).IsUnique();

        builder.HasQueryFilter(r => !r.IsDeleted);
    }
}
