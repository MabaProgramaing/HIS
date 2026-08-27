using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class CycleCountConfiguration : IEntityTypeConfiguration<CycleCount>
{
    public void Configure(EntityTypeBuilder<CycleCount> builder)
    {
        builder.ToTable("CycleCounts", "inventory");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Number).HasMaxLength(32).IsRequired();
        builder.Property(c => c.WarehouseId).IsRequired();
        builder.Property(c => c.ScheduledDate).IsRequired();
        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.Notes).HasMaxLength(1000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.WarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Lines)
            .WithOne()
            .HasForeignKey(l => l.CycleCountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(c => c.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(c => c.Number).IsUnique();
    }
}
