using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> builder)
    {
        builder.ToTable("ItemBarcodes", "inventory");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.ItemId).IsRequired();
        builder.Property(b => b.Code).HasMaxLength(64).IsRequired();
        builder.Property(b => b.Type).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(b => b.UnitsPerScan).HasPrecision(18, 4).IsRequired();
        builder.Property(b => b.IsPrimary).IsRequired();
        builder.Property(b => b.IsActive).IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(256);

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Cascade);

        // A code must resolve to exactly one item, or a scan is ambiguous at the point it matters most.
        builder.HasIndex(b => b.Code).IsUnique();
        builder.HasIndex(b => b.ItemId);
    }
}

public sealed class LabelTemplateConfiguration : IEntityTypeConfiguration<LabelTemplate>
{
    public void Configure(EntityTypeBuilder<LabelTemplate> builder)
    {
        builder.ToTable("LabelTemplates", "inventory");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Code).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(128).IsRequired();
        builder.Property(t => t.ArabicName).HasMaxLength(128);
        builder.Property(t => t.Purpose).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(t => t.Symbology).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(t => t.WidthMm).HasPrecision(9, 2).IsRequired();
        builder.Property(t => t.HeightMm).HasPrecision(9, 2).IsRequired();
        builder.Property(t => t.FooterText).HasMaxLength(256);

        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.RowVersion).IsConcurrencyToken();

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.Purpose);
    }
}
