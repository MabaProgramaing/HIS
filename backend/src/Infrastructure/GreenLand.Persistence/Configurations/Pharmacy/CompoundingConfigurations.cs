using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for compounding (spec §33, §34, §48). `CompoundingIngredientUse` is indexed by stock lot
/// for the same reason `DispenseLine` is: a recall on an ingredient lot has to reach the finished
/// preparations, and from there the patients (§39).
/// </summary>
public sealed class CompoundingFormulaConfiguration : IEntityTypeConfiguration<CompoundingFormula>
{
    public void Configure(EntityTypeBuilder<CompoundingFormula> builder)
    {
        builder.ToTable("CompoundingFormulas", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(300).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(300);
        builder.Property(x => x.CompoundingType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.ProducedMedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany()
            .HasForeignKey(x => x.YieldUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.CompoundingType, x.IsActive });
    }
}

public sealed class CompoundingFormulaVersionConfiguration : IEntityTypeConfiguration<CompoundingFormulaVersion>
{
    public void Configure(EntityTypeBuilder<CompoundingFormulaVersion> builder)
    {
        builder.ToTable("CompoundingFormulaVersions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Procedure).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.ExpectedYield).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.YieldTolerancePercent).HasPrecision(5, 2);
        builder.Property(x => x.Packaging).HasMaxLength(300);
        builder.Property(x => x.StabilityReference).HasMaxLength(500);
        builder.Property(x => x.EquipmentNotes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingFormula>().WithMany()
            .HasForeignKey(x => x.CompoundingFormulaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.StorageConditionItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Ingredients).WithOne()
            .HasForeignKey(i => i.CompoundingFormulaVersionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Ingredients).HasField("_ingredients").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.CompoundingFormulaId, x.Version }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Status);
    }
}

public sealed class CompoundingFormulaIngredientConfiguration : IEntityTypeConfiguration<CompoundingFormulaIngredient>
{
    public void Configure(EntityTypeBuilder<CompoundingFormulaIngredient> builder)
    {
        builder.ToTable("CompoundingFormulaIngredients", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 6).IsRequired();
        builder.Property(x => x.IsBaseSolution).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany()
            .HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CompoundingFormulaVersionId);
    }
}

public sealed class CompoundingOrderConfiguration : IEntityTypeConfiguration<CompoundingOrder>
{
    public void Configure(EntityTypeBuilder<CompoundingOrder> builder)
    {
        builder.ToTable("CompoundingOrders", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.RequestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.RequestedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.TotalVolumeMl).HasPrecision(18, 3);
        builder.Property(x => x.InfusionRateMlPerHour).HasPrecision(18, 3);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingFormulaVersion>().WithMany()
            .HasForeignKey(x => x.CompoundingFormulaVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany()
            .HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Status, x.PharmacyLocationId });
        builder.HasIndex(x => x.PatientId);
    }
}

public sealed class CompoundedPreparationConfiguration : IEntityTypeConfiguration<CompoundedPreparation>
{
    public void Configure(EntityTypeBuilder<CompoundedPreparation> builder)
    {
        builder.ToTable("CompoundedPreparations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchNumber).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PreparedAt).IsRequired();
        builder.Property(x => x.ActualYield).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.YieldVariance).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.WorkAreaReference).HasMaxLength(200);
        builder.Property(x => x.TotalVolumeMl).HasPrecision(18, 3);
        builder.Property(x => x.TotalKilocalories).HasPrecision(18, 3);
        builder.Property(x => x.OsmolarityMOsmPerL).HasPrecision(18, 3);
        builder.Property(x => x.RejectionNotes).HasMaxLength(2000);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingOrder>().WithMany()
            .HasForeignKey(x => x.CompoundingOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CompoundingFormulaVersion>().WithMany()
            .HasForeignKey(x => x.CompoundingFormulaVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany()
            .HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PreparedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CheckedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.RejectionReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CleanRoomWorkArea>().WithMany()
            .HasForeignKey(x => x.CleanRoomWorkAreaId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.BatchNumber).IsUnique().HasFilter("\"IsDeleted\" = false");
        // The excursion sweep asks for one area's batches and filters the window in memory.
        builder.HasIndex(x => x.CleanRoomWorkAreaId);
        builder.HasIndex(x => new { x.Status, x.PharmacyLocationId });
        builder.HasIndex(x => x.CompoundingOrderId);
    }
}

public sealed class CompoundingIngredientUseConfiguration : IEntityTypeConfiguration<CompoundingIngredientUse>
{
    public void Configure(EntityTypeBuilder<CompoundingIngredientUse> builder)
    {
        builder.ToTable("CompoundingIngredientUses", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 6).IsRequired();
        builder.Property(x => x.PlannedQuantity).HasPrecision(18, 6);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.StockSourceKey).HasMaxLength(64).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundedPreparation>().WithMany()
            .HasForeignKey(x => x.CompoundedPreparationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany()
            .HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany()
            .HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);

        // Lot-first, so "which preparations used this recalled ingredient lot" is one lookup.
        builder.HasIndex(x => x.StockLotId);
        builder.HasIndex(x => x.CompoundedPreparationId);
        builder.HasIndex(x => x.StockSourceKey).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
