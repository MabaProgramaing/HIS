using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class TemperatureReadingConfiguration : IEntityTypeConfiguration<TemperatureReading>
{
    public void Configure(EntityTypeBuilder<TemperatureReading> builder)
    {
        builder.ToTable("TemperatureReadings", "inventory");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.WarehouseId).IsRequired();
        builder.Property(r => r.TemperatureCelsius).HasPrecision(9, 2).IsRequired();
        builder.Property(r => r.HumidityPercent).HasPrecision(5, 2);
        builder.Property(r => r.ReadingAt).IsRequired();
        builder.Property(r => r.Source).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.DeviceReference).HasMaxLength(64);
        builder.Property(r => r.MinAllowedCelsius).HasPrecision(9, 2);
        builder.Property(r => r.MaxAllowedCelsius).HasPrecision(9, 2);
        builder.Property(r => r.IsExcursion).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(512);

        builder.Ignore(r => r.DeviationCelsius);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(r => r.LocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.WarehouseId, r.LocationId });
        builder.HasIndex(r => r.IsExcursion);
    }
}

public sealed class TemperatureExcursionConfiguration : IEntityTypeConfiguration<TemperatureExcursion>
{
    public void Configure(EntityTypeBuilder<TemperatureExcursion> builder)
    {
        builder.ToTable("TemperatureExcursions", "inventory");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Number).HasMaxLength(32).IsRequired();
        builder.Property(e => e.WarehouseId).IsRequired();
        builder.Property(e => e.StartedAt).IsRequired();
        builder.Property(e => e.PeakTemperatureCelsius).HasPrecision(9, 2).IsRequired();
        builder.Property(e => e.MinAllowedCelsius).HasPrecision(9, 2);
        builder.Property(e => e.MaxAllowedCelsius).HasPrecision(9, 2);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.ReadingCount).IsRequired();
        builder.Property(e => e.ReviewNotes).HasMaxLength(2048);

        builder.Ignore(e => e.DurationMinutes);
        builder.Ignore(e => e.IsOngoing);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(e => e.LocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.Number).IsUnique();
        builder.HasIndex(e => e.Status);
        builder.HasIndex(e => new { e.WarehouseId, e.LocationId });
    }
}
