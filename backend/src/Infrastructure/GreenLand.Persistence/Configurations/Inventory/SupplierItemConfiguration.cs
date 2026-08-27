using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class SupplierItemConfiguration : IEntityTypeConfiguration<SupplierItem>
{
    public void Configure(EntityTypeBuilder<SupplierItem> builder)
    {
        builder.ToTable("SupplierItems", "inventory");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SupplierId).IsRequired();
        builder.Property(x => x.ItemId).IsRequired();
        builder.Property(x => x.SupplierPartNumber).HasMaxLength(120);
        builder.Property(x => x.PackSize).HasPrecision(18, 4);
        builder.Property(x => x.MinimumOrderQuantity).HasPrecision(18, 4);
        builder.Property(x => x.LastPrice).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasMaxLength(3);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SupplierId, x.ItemId }).IsUnique();
        builder.HasIndex(x => x.ItemId);
    }
}
