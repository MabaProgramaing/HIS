using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ItemClassificationConfiguration : IEntityTypeConfiguration<ItemClassification>
{
    public void Configure(EntityTypeBuilder<ItemClassification> builder)
    {
        builder.ToTable("ItemClassifications", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.Abc).HasConversion<string>().HasMaxLength(1);
        builder.Property(c => c.Ved).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.AnnualConsumptionValue).HasPrecision(18, 4);
        builder.Property(c => c.CumulativeValuePercent).HasPrecision(9, 4);
        builder.Property(c => c.VedRationale).HasMaxLength(1024);

        builder.Ignore(c => c.CombinedClass);
        builder.Ignore(c => c.SuggestedCountIntervalDays);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Cascade);

        // One classification per item. Two would let a report pick either at random.
        builder.HasIndex(c => c.ItemId).IsUnique();
        builder.HasIndex(c => c.Abc);
        builder.HasIndex(c => c.Ved);
    }
}
