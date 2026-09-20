using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The pharmacy stock worklist projection (HIS-072). A read model kept by the Inventory-event
/// projector: no foreign key to the stock lot (the lot id is a plain key with Guid.Empty meaning
/// "not about a lot"), so an Inventory clean-up never has to know the pharmacy remembers it.
/// </summary>
public sealed class PharmacyStockWorklistItemConfiguration : IEntityTypeConfiguration<PharmacyStockWorklistItem>
{
    public void Configure(EntityTypeBuilder<PharmacyStockWorklistItem> builder)
    {
        builder.ToTable("PharmacyStockWorklistItems", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.AvailableQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ThresholdQuantity).HasPrecision(18, 4);
        builder.Property(x => x.OpenDemandQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);

        // One line per location, item, kind and lot -- the evaluator upserts against exactly this key.
        builder.HasIndex(x => new { x.PharmacyLocationId, x.InventoryItemId, x.Kind, x.StockLotId })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Kind, x.ResolvedAt });
        builder.HasIndex(x => x.WarehouseId);
        builder.HasIndex(x => x.MedicationProductId);
        builder.HasIndex(x => x.MedicationConceptId);
    }
}

public sealed class LotSelectionPolicyConfiguration : IEntityTypeConfiguration<LotSelectionPolicy>
{
    public void Configure(EntityTypeBuilder<LotSelectionPolicy> builder)
    {
        builder.ToTable("LotSelectionPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ShelfLifeMarginDays).IsRequired();
        builder.Property(x => x.AllowLotOverride).IsRequired();
        builder.Property(x => x.AllowShortShelfLifeOverride).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        // One row per facility; the enterprise default is the row with no facility (NULLs are distinct
        // in a unique index, so that one is kept single by the save handler, not the database).
        builder.HasIndex(x => x.FacilityId).IsUnique().HasFilter("\"IsDeleted\" = false AND \"FacilityId\" IS NOT NULL");
    }
}

public sealed class PharmacyReservationPolicyConfiguration : IEntityTypeConfiguration<PharmacyReservationPolicy>
{
    public void Configure(EntityTypeBuilder<PharmacyReservationPolicy> builder)
    {
        builder.ToTable("PharmacyReservationPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.HighCostUnitThreshold).HasPrecision(18, 4);
        builder.Property(x => x.ReservationTtlHours).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FacilityId).IsUnique().HasFilter("\"IsDeleted\" = false AND \"FacilityId\" IS NOT NULL");
    }
}
