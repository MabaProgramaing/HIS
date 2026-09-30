using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for the controlled-drug accountability layer (spec §22, §48). The register index leads
/// with (location, product, lot, occurred-at) because every question the register answers -- the
/// balance at a moment, the movements in a shift -- is that slice in time order.
/// </summary>
public sealed class ControlledDrugRegisterEntryConfiguration : IEntityTypeConfiguration<ControlledDrugRegisterEntry>
{
    public void Configure(EntityTypeBuilder<ControlledDrugRegisterEntry> builder)
    {
        builder.ToTable("ControlledDrugRegisterEntries", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntryType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DispenseLine>().WithMany().HasForeignKey(x => x.DispenseLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyReturnLine>().WithMany().HasForeignKey(x => x.PharmacyReturnLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ControlledDrugRegisterEntry>().WithMany().HasForeignKey(x => x.ReversesEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // The other party in the custody transfer (HIS-090); Restrict, because a user a custody
        // record names should not be removable out from under it.
        builder.HasOne<GreenLand.Domain.Entities.Shared.AppUser>().WithMany()
            .HasForeignKey(x => x.CounterpartyUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PharmacyLocationId, x.MedicationProductId, x.StockLotId, x.OccurredAt });
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.DispenseLineId);
    }
}

public sealed class ControlledDrugReconciliationConfiguration : IEntityTypeConfiguration<ControlledDrugReconciliation>
{
    public void Configure(EntityTypeBuilder<ControlledDrugReconciliation> builder)
    {
        builder.ToTable("ControlledDrugReconciliations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OpeningBalance).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ExpectedClosingBalance).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.CountedClosingBalance).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CountedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyLocationId, x.MedicationProductId, x.PeriodEnd });
        builder.HasIndex(x => x.Status);
    }
}

public sealed class ControlledDrugDiscrepancyConfiguration : IEntityTypeConfiguration<ControlledDrugDiscrepancy>
{
    public void Configure(EntityTypeBuilder<ControlledDrugDiscrepancy> builder)
    {
        builder.ToTable("ControlledDrugDiscrepancies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Variance).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Findings).HasMaxLength(4000);
        builder.Property(x => x.EvidenceReference).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ControlledDrugReconciliation>().WithMany()
            .HasForeignKey(x => x.ControlledDrugReconciliationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RaisedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ResolutionReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Status, x.RaisedAt });
        builder.HasIndex(x => x.ControlledDrugReconciliationId);
    }
}
