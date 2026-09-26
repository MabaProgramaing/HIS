using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class InventoryPostingAccountMapConfiguration : IEntityTypeConfiguration<InventoryPostingAccountMap>
{
    public void Configure(EntityTypeBuilder<InventoryPostingAccountMap> builder)
    {
        builder.ToTable("InventoryPostingAccountMaps", "inventory");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Purpose).IsRequired();
        builder.Property(m => m.AccountId).IsRequired();
        builder.Property(m => m.IsActive).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        // One mapping per purpose per facility, and one fallback per purpose. Without this a second
        // row for the same purpose would silently decide postings by whichever the query returned
        // first.
        builder.HasIndex(m => new { m.Purpose, m.FacilityId }).IsUnique();

        builder.HasQueryFilter(m => !m.IsDeleted);
    }
}
