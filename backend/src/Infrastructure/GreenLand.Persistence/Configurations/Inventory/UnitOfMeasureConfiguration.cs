using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("UnitsOfMeasure", "inventory");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Code).HasMaxLength(16).IsRequired();
        builder.Property(u => u.Name).HasMaxLength(100).IsRequired();
        builder.Property(u => u.ArabicName).HasMaxLength(100);
        builder.Property(u => u.IsActive).IsRequired();

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasIndex(u => u.Code).IsUnique();
    }
}
