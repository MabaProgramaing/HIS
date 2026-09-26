using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for the shortage board and the clinical half of a recall (spec §39, §40). The recall
/// itself belongs to Inventory; <see cref="RecallFollowUp"/> points at it and adds only what Inventory
/// cannot know — who already received the lot and what became of it.
/// </summary>
public sealed class MedicationShortageConfiguration : IEntityTypeConfiguration<MedicationShortage>
{
    public void Configure(EntityTypeBuilder<MedicationShortage> builder)
    {
        builder.ToTable("MedicationShortages", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.StartDate).IsRequired();
        builder.Property(x => x.Source).HasMaxLength(300);
        builder.Property(x => x.Guidance).HasMaxLength(2000);
        builder.Property(x => x.DeclaredAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany()
            .HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany()
            .HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.DeclaredByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);

        // The board is read by medication, and almost always for the live ones.
        builder.HasIndex(x => new { x.MedicationConceptId, x.EndDate });
        builder.HasIndex(x => x.PharmacyLocationId);
    }
}

public sealed class RecallFollowUpConfiguration : IEntityTypeConfiguration<RecallFollowUp>
{
    public void Configure(EntityTypeBuilder<RecallFollowUp> builder)
    {
        builder.ToTable("RecallFollowUps", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RetrievedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.ExposureKind).HasConversion<string>().HasMaxLength(24).IsRequired();

        // Derived from the quantities and the status; stored nowhere, so it cannot disagree with them.
        builder.Ignore(x => x.UnaccountedQuantity);
        builder.Property(x => x.PatientContactReference).HasMaxLength(200);
        builder.Property(x => x.EvidenceReference).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ProductRecall>().WithMany()
            .HasForeignKey(x => x.ProductRecallId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DispenseLine>().WithMany()
            .HasForeignKey(x => x.DispenseLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CompoundedPreparation>().WithMany()
            .HasForeignKey(x => x.CompoundedPreparationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationKit>().WithMany()
            .HasForeignKey(x => x.MedicationKitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FloorStockReplenishmentLine>().WithMany()
            .HasForeignKey(x => x.FloorStockReplenishmentLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyAttachment>().WithMany()
            .HasForeignKey(x => x.AttachmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.AcknowledgedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProductRecallId, x.Status });

        // Regenerating a recall's follow-up list must never duplicate work already done, so the thing
        // being chased is unique within the recall.
        builder.HasIndex(x => new { x.ProductRecallId, x.DispenseLineId })
            .IsUnique().HasFilter("\"DispenseLineId\" IS NOT NULL AND \"IsDeleted\" = false");
        builder.HasIndex(x => new { x.ProductRecallId, x.CompoundedPreparationId })
            .IsUnique().HasFilter("\"CompoundedPreparationId\" IS NOT NULL AND \"IsDeleted\" = false");
        builder.HasIndex(x => new { x.ProductRecallId, x.MedicationKitId })
            .IsUnique().HasFilter("\"MedicationKitId\" IS NOT NULL AND \"IsDeleted\" = false");
        builder.HasIndex(x => new { x.ProductRecallId, x.FloorStockReplenishmentLineId })
            .IsUnique().HasFilter("\"FloorStockReplenishmentLineId\" IS NOT NULL AND \"IsDeleted\" = false");

        // The traceability report groups by where it went; the ward is what a charge nurse is asked about.
        builder.HasIndex(x => new { x.ProductRecallId, x.WardId });
    }
}
