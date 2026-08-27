using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Items", "inventory");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Code).HasMaxLength(64).IsRequired();
        builder.Property(i => i.Name).HasMaxLength(300).IsRequired();
        builder.Property(i => i.ArabicName).HasMaxLength(300);
        builder.Property(i => i.Description).HasMaxLength(2000);
        builder.Property(i => i.Barcode).HasMaxLength(64);
        builder.Property(i => i.CategoryId).IsRequired();
        builder.Property(i => i.BaseUomId).IsRequired();
        builder.Property(i => i.LotTrackingRequired).IsRequired();
        builder.Property(i => i.ExpiryTrackingRequired).IsRequired();
        builder.Property(i => i.SerialTrackingRequired).IsRequired().HasDefaultValue(false);
        builder.Property(i => i.ManufacturerId);
        builder.Property(i => i.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue(ItemType.Consumable);
        builder.Property(i => i.MinQuantity).HasPrecision(18, 4);
        builder.Property(i => i.UnitsPerCarton).HasPrecision(18, 4);
        builder.Property(i => i.IsActive).IsRequired();

        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.HasOne<ItemCategory>()
            .WithMany()
            .HasForeignKey(i => i.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UnitOfMeasure>()
            .WithMany()
            .HasForeignKey(i => i.BaseUomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(i => i.Tags)
            .WithMany()
            .UsingEntity(j => j.ToTable("ItemTagAssignments", "inventory"));

        builder.HasIndex(i => i.Code).IsUnique();
        // Partial unique index: barcode is optional, and multiple items with no barcode set must
        // not collide against each other (a plain unique index would treat all those NULLs as
        // distinct in Postgres anyway, but this is explicit rather than relying on that default).
        builder.HasIndex(i => i.Barcode).IsUnique().HasFilter("\"Barcode\" IS NOT NULL");
        builder.HasIndex(i => i.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
