using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class CycleCountLineConfiguration : IEntityTypeConfiguration<CycleCountLine>
{
    public void Configure(EntityTypeBuilder<CycleCountLine> builder)
    {
        builder.ToTable("CycleCountLines", "inventory");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.CycleCountId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.ExpectedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(l => l.CountedQuantity).HasPrecision(18, 4);

        // Spec §23.2: capture by item/location/batch/serial/status. All nullable -- a warehouse-wide
        // count of a non-lot item legitimately records none of them.
        builder.Property(l => l.LocationId);
        builder.Property(l => l.StockLotId);
        builder.Property(l => l.StockSerialId);
        builder.Property(l => l.StockStatus).HasConversion<string>().HasMaxLength(20)
            .IsRequired().HasDefaultValue(GreenLand.Domain.Entities.Inventory.StockStatus.Available);

        builder.Property(l => l.FirstCountedQuantity).HasPrecision(18, 4);
        builder.Property(l => l.RecountReason).HasMaxLength(512);

        builder.Ignore(l => l.WasRecounted);

        builder.Ignore(l => l.Variance);

        builder.HasOne<Item>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.CycleCountId);
    }
}
