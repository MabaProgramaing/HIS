using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Inventory;

public sealed class ReplenishmentSuggestionConfiguration : IEntityTypeConfiguration<ReplenishmentSuggestion>
{
    public void Configure(EntityTypeBuilder<ReplenishmentSuggestion> builder)
    {
        builder.ToTable("ReplenishmentSuggestions", "inventory");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.ItemId).IsRequired();
        builder.Property(s => s.WarehouseId).IsRequired();
        builder.Property(s => s.Action).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(s => s.SuggestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.OverriddenQuantity).HasPrecision(18, 4);
        builder.Property(s => s.OverrideReason).HasMaxLength(1024);

        // The stored inputs (spec §19.3): a recommendation nobody can retrace is one nobody can trust.
        builder.Property(s => s.QuantityOnHand).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.ReorderPoint).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.ParQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.SafetyStock).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.AverageDailyConsumption).HasPrecision(18, 6).IsRequired();
        builder.Property(s => s.ConsumptionWindowDays).IsRequired();
        builder.Property(s => s.LeadTimeDays);
        builder.Property(s => s.OnOrderQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.ReservedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.LeadTimeDemand).HasPrecision(18, 4).IsRequired();

        builder.Property(s => s.CalculatedAt).IsRequired();
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.Ignore(s => s.EffectiveQuantity);

        builder.HasOne<Item>().WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(s => s.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.WarehouseId, s.Status });
        builder.HasIndex(s => new { s.ItemId, s.WarehouseId, s.Status });
    }
}
