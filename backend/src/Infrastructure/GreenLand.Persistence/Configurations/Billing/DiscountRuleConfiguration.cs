using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Billing;

public sealed class DiscountRuleConfiguration : IEntityTypeConfiguration<DiscountRule>
{
    public void Configure(EntityTypeBuilder<DiscountRule> builder)
    {
        builder.ToTable("DiscountRules", "billing");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.SortOrder).IsRequired();
        builder.Property(r => r.Stage).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(r => r.ValueType).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(r => r.Value).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.MinimumQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(r => r.MinimumAmount).HasPrecision(18, 4).IsRequired();
        builder.Ignore(r => r.Specificity);
        builder.Ignore(r => r.Breakpoint);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ItemCategory>().WithMany().HasForeignKey(r => r.ItemCategoryId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.DiscountRuleSetId, r.SortOrder }).IsUnique();
        builder.HasIndex(r => r.ItemId);
        builder.HasIndex(r => r.ItemCategoryId);
    }
}
