using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ProductRecallConfiguration : IEntityTypeConfiguration<ProductRecall>
{
    public void Configure(EntityTypeBuilder<ProductRecall> builder)
    {
        builder.ToTable("ProductRecalls", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(32).IsRequired();
        builder.Property(r => r.ExternalReference).HasMaxLength(128);
        builder.Property(r => r.ItemId).IsRequired();
        builder.Property(r => r.Source).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Classification).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Reason).HasMaxLength(512).IsRequired();
        builder.Property(r => r.NoticeText).HasMaxLength(4000);
        builder.Property(r => r.ClosureNote).HasMaxLength(1024);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(r => r.ManufacturerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Lots)
            .WithOne()
            .HasForeignKey(l => l.ProductRecallId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(r => r.Lots).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Number).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.ItemId);
    }
}

public sealed class ProductRecallLotConfiguration : IEntityTypeConfiguration<ProductRecallLot>
{
    public void Configure(EntityTypeBuilder<ProductRecallLot> builder)
    {
        builder.ToTable("ProductRecallLots", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.ProductRecallId).IsRequired();
        builder.Property(l => l.StockLotId).IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(64);
        builder.Property(l => l.QuantityBlocked).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.QuantityQuarantined).HasPrecision(18, 4).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<StockLot>().WithMany().HasForeignKey(l => l.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.ProductRecallId, l.StockLotId }).IsUnique();
    }
}
