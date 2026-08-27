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
        builder.Property(w => w.ArabicName).HasMaxLength(300);
        builder.Property(w => w.IsActive).IsRequired();

        builder.Property(w => w.Type).IsRequired().HasDefaultValue(WarehouseType.MainWarehouse);
        builder.Property(w => w.AddressLine1).HasMaxLength(200);
        builder.Property(w => w.AddressLine2).HasMaxLength(200);
        builder.Property(w => w.City).HasMaxLength(100);
        builder.Property(w => w.Region).HasMaxLength(100);
        builder.Property(w => w.ManagerName).HasMaxLength(150);
        builder.Property(w => w.ManagerContact).HasMaxLength(150);
        builder.Property(w => w.CapacityNotes).HasMaxLength(500);
        builder.Property(w => w.IsDepartmentDestination).IsRequired().HasDefaultValue(false);
        builder.Property(w => w.FacilityId);

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasIndex(w => w.Code).IsUnique();
        builder.HasIndex(w => w.FacilityId);
    }
}
