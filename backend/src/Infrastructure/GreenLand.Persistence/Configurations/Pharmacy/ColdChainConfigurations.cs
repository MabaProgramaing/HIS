using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The pharmacist's work item for an Inventory temperature excursion (HIS-080).</summary>
public sealed class ColdChainReviewConfiguration : IEntityTypeConfiguration<ColdChainReview>
{
    public void Configure(EntityTypeBuilder<ColdChainReview> builder)
    {
        builder.ToTable("ColdChainReviews", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExcursionNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.PeakTemperatureCelsius).HasPrecision(6, 2).IsRequired();
        builder.Property(x => x.MinAllowedCelsius).HasPrecision(6, 2);
        builder.Property(x => x.MaxAllowedCelsius).HasPrecision(6, 2);
        builder.Property(x => x.Decision).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.DecisionNotes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<TemperatureExcursion>().WithMany().HasForeignKey(x => x.TemperatureExcursionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lots).WithOne().HasForeignKey(l => l.ColdChainReviewId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lots).UsePropertyAccessMode(PropertyAccessMode.Field);

        // One review per excursion: two pharmacists holding the same stock for different reasons is
        // how a lot ends up released by one and condemned by the other.
        builder.HasIndex(x => x.TemperatureExcursionId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Decision);
    }
}

public sealed class ColdChainReviewLotConfiguration : IEntityTypeConfiguration<ColdChainReviewLot>
{
    public void Configure(EntityTypeBuilder<ColdChainReviewLot> builder)
    {
        builder.ToTable("ColdChainReviewLots", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.QuantityAtRisk).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);

        // The gate reads this column for every candidate lot on every dispense.
        builder.HasIndex(x => x.StockLotId);
        builder.HasIndex(x => x.ColdChainReviewId);
    }
}

/// <summary>The outpatient cold-chain hand-off for one dispense (HIS-080).</summary>
public sealed class ColdChainHandoffConfiguration : IEntityTypeConfiguration<ColdChainHandoff>
{
    public void Configure(EntityTypeBuilder<ColdChainHandoff> builder)
    {
        builder.ToTable("ColdChainHandoffs", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Packaging).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.HandedOverByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.DispenseId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.PatientId);
    }
}
