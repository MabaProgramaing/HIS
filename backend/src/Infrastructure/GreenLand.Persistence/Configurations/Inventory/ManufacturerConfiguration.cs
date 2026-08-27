using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ManufacturerConfiguration : IEntityTypeConfiguration<Manufacturer>
{
    public void Configure(EntityTypeBuilder<Manufacturer> builder)
    {
        builder.ToTable("Manufacturers", "inventory");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Code).HasMaxLength(32).IsRequired();
        builder.Property(m => m.Name).HasMaxLength(200).IsRequired();
        builder.Property(m => m.ArabicName).HasMaxLength(300);
        builder.Property(m => m.Country).HasMaxLength(100);
        builder.Property(m => m.IsActive).IsRequired();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasIndex(m => m.Code).IsUnique();
    }
}
