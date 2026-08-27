using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class WarehouseLocationConfiguration : IEntityTypeConfiguration<WarehouseLocation>
{
    public void Configure(EntityTypeBuilder<WarehouseLocation> builder)
    {
        builder.ToTable("WarehouseLocations", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.WarehouseId).IsRequired();
        builder.Property(l => l.Code).HasMaxLength(32).IsRequired();
        builder.Property(l => l.Name).HasMaxLength(200).IsRequired();
        builder.Property(l => l.ArabicName).HasMaxLength(300);
        builder.Property(l => l.LocationType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.Level).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.Capacity).HasPrecision(18, 3);
        builder.Property(l => l.MinTemperatureCelsius).HasPrecision(6, 2);
        builder.Property(l => l.MaxTemperatureCelsius).HasPrecision(6, 2);
        builder.Property(l => l.SecurityClass).HasMaxLength(50);
        builder.Property(l => l.IsActive).IsRequired();

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(l => l.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<WarehouseLocation>()
            .WithMany()
            .HasForeignKey(l => l.ParentLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.WarehouseId, l.Code }).IsUnique();
        builder.HasIndex(l => l.ParentLocationId);
    }
}
