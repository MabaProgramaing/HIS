using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Replenishment recommendations (HIS-076). One row per location, product and day -- the unique index
/// is what makes recalculation idempotent, so a second run of the day updates rather than duplicates.
/// </summary>
public sealed class PharmacyReplenishmentRecommendationConfiguration : IEntityTypeConfiguration<PharmacyReplenishmentRecommendation>
{
    public void Configure(EntityTypeBuilder<PharmacyReplenishmentRecommendation> builder)
    {
        builder.ToTable("PharmacyReplenishmentRecommendations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.QuantityOnHand).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ReservedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ReorderPoint).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ParQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.SafetyStock).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.AverageDailyDispensed).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.CoverDays).HasPrecision(18, 2);
        builder.Property(x => x.RawSuggestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.SuggestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.UnitsPerPackage).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.SubstitutionAcceptability).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.DepartmentRequisitionNumber).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(x => x.RequiredManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationShortage>().WithMany().HasForeignKey(x => x.MedicationShortageId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<DepartmentRequisition>().WithMany().HasForeignKey(x => x.DepartmentRequisitionId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => new { x.PharmacyLocationId, x.MedicationProductId, x.RecommendationDate })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.RecommendationDate, x.Priority });
        builder.HasIndex(x => x.DepartmentRequisitionId);
    }
}
