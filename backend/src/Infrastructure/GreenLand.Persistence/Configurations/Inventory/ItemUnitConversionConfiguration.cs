using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ItemUnitConversionConfiguration : IEntityTypeConfiguration<ItemUnitConversion>
{
    public void Configure(EntityTypeBuilder<ItemUnitConversion> builder)
    {
        builder.ToTable("ItemUnitConversions", "inventory");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ItemId).IsRequired();
        builder.Property(x => x.FromUomId).IsRequired();
        builder.Property(x => x.ToUomId).IsRequired();
        builder.Property(x => x.Factor).HasPrecision(18, 6).IsRequired();
        builder.Property(x => x.ConversionType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.FromUomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.ToUomId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ItemId, x.FromUomId, x.ToUomId, x.ConversionType }).IsUnique();
    }
}
