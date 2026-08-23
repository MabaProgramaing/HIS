using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("Warehouses", "inventory");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.Code).HasMaxLength(32).IsRequired();
        builder.Property(w => w.Name).HasMaxLength(200).IsRequired();
        builder.Property(w => w.IsActive).IsRequired();

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasIndex(w => w.Code).IsUnique();
    }
}
