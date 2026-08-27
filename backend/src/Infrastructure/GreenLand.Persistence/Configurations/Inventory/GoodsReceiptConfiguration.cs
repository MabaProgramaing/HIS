using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("GoodsReceipts", "inventory");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Number).HasMaxLength(32).IsRequired();
        builder.Property(g => g.PurchaseOrderId).IsRequired();
        builder.Property(g => g.ReceivedAt).IsRequired();
        builder.Property(g => g.ReferenceNumber).HasMaxLength(64);
        builder.Property(g => g.Status).IsRequired().HasConversion<string>().HasMaxLength(32);

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(g => g.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(g => g.Lines)
            .WithOne()
            .HasForeignKey(l => l.GoodsReceiptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(g => g.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(g => g.Number).IsUnique();
    }
}
