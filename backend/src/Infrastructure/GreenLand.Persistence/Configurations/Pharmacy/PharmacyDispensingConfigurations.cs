using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for the dispensing pipeline (spec §15, §16, §24, §48). The traceability columns on
/// <see cref="DispenseLine"/> are indexed for the two questions the spec asks pharmacy to answer
/// quickly: what did this patient receive, and who received this lot (§39).
/// </summary>
public sealed class PharmacyOrderConfiguration : IEntityTypeConfiguration<PharmacyOrder>
{
    public void Configure(EntityTypeBuilder<PharmacyOrder> builder)
    {
        builder.ToTable("PharmacyOrders", "pharmacy");
        builder.Property(x => x.ReservedStockQuantity).HasPrecision(18, 4);
        // Pharmacy resolves the frequency's dosing semantics through this (HIS-105); Restrict because a
        // catalogue item must not be deletable out from under an order that cites it.
        builder.HasOne<GreenLand.Domain.Entities.Emr.ClinicalCatalogItem>().WithMany()
            .HasForeignKey(o => o.FrequencyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(o => o.FrequencyItemId);

        builder.HasIndex(x => x.StockReservationId);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MedicationDisplay).HasMaxLength(300).IsRequired();
        builder.Property(x => x.DoseDisplay).HasMaxLength(100);
        builder.Property(x => x.DoseValue).HasPrecision(18, 4);
        builder.Property(x => x.Route).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.FrequencyDisplay).HasMaxLength(200);
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.OrderVersion).IsRequired();
        builder.Property(x => x.IsCurrentVersion).IsRequired();
        builder.Property(x => x.AmendmentReason).HasMaxLength(1000);
        builder.Property(x => x.StatusBeforeHold).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RequestedQuantity).HasPrecision(18, 4);
        builder.Property(x => x.DispensedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Instructions).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationOrder>().WithMany().HasForeignKey(x => x.MedicationOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DoseUnitItemId).OnDelete(DeleteBehavior.Restrict);

        // Each version of the clinical order is its own row (HIS-082), so uniqueness is on the
        // *current* one: exactly one live queue entry per clinical order, with the superseded
        // versions beside it. This is what makes a replayed order message an update rather than a
        // duplicate (spec §15).
        builder.HasIndex(x => x.MedicationOrderId).IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"IsCurrentVersion\" = true");
        builder.HasOne<PharmacyOrder>().WithMany()
            .HasForeignKey(x => x.SupersedesPharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SupersedesPharmacyOrderId);
        builder.HasIndex(x => new { x.Status, x.Priority });
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.PharmacyLocationId);
    }
}

public sealed class PharmacyVerificationConfiguration : IEntityTypeConfiguration<PharmacyVerification>
{
    public void Configure(EntityTypeBuilder<PharmacyVerification> builder)
    {
        builder.ToTable("PharmacyVerifications", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderVersion).IsRequired();
        builder.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.VerifiedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(4000);
        builder.Property(x => x.DecisionSupportDegraded).IsRequired();
        builder.Property(x => x.DegradedReason).HasMaxLength(500);
        builder.Property(x => x.KnowledgeSourceVersion).HasMaxLength(64);

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PharmacistUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Issues).WithOne()
            .HasForeignKey(i => i.PharmacyVerificationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Issues).HasField("_issues").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.RuleEvaluations).WithOne()
            .HasForeignKey(e => e.PharmacyVerificationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.RuleEvaluations).HasField("_ruleEvaluations").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.PharmacyOrderId, x.OrderVersion });
    }
}

public sealed class VerificationIssueConfiguration : IEntityTypeConfiguration<VerificationIssue>
{
    public void Configure(EntityTypeBuilder<VerificationIssue> builder)
    {
        builder.ToTable("VerificationIssues", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.IssueType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Detail).HasMaxLength(2000);
        builder.Property(x => x.RuleSource).HasMaxLength(100);
        builder.Property(x => x.RuleVersion).HasMaxLength(50);
        builder.Property(x => x.IsOverridden).IsRequired();
        builder.Property(x => x.OverrideNotes).HasMaxLength(2000);

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.RelatedMedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.OverriddenByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PharmacyVerificationId);
        builder.HasIndex(x => new { x.Severity, x.IsOverridden });
    }
}

public sealed class PrescriberClarificationConfiguration : IEntityTypeConfiguration<PrescriberClarification>
{
    public void Configure(EntityTypeBuilder<PrescriberClarification> builder)
    {
        builder.ToTable("PrescriberClarifications", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderVersion).IsRequired();
        builder.Property(x => x.IssueType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Question).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RaisedAt).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Response).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RaisedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PrescriberUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RespondedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Allergy>().WithMany().HasForeignKey(x => x.RelatedAllergyId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PharmacyOrderId, x.Status });
        builder.HasIndex(x => x.RelatedAllergyId);
        builder.HasIndex(x => new { x.Status, x.RaisedAt });
    }
}

public sealed class DispenseConfiguration : IEntityTypeConfiguration<Dispense>
{
    public void Configure(EntityTypeBuilder<Dispense> builder)
    {
        builder.ToTable("Dispenses", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.StockCommitError).HasMaxLength(1000);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DispensedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CheckedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.ReversalOfDispenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.RetrospectiveCorrectionReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReversedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReversalWitnessUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines).WithOne()
            .HasForeignKey(l => l.DispenseId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyOrderId, x.Status });
        builder.HasIndex(x => new { x.PatientId, x.Status });
        builder.HasIndex(x => x.Status);
    }
}

public sealed class DispenseLineConfiguration : IEntityTypeConfiguration<DispenseLine>
{
    public void Configure(EntityTypeBuilder<DispenseLine> builder)
    {
        builder.ToTable("DispenseLines", "pharmacy");
        builder.Property(x => x.StockQuantity).HasPrecision(18, 4);
        builder.Property(x => x.LotOverrideComment).HasMaxLength(500);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.StockSourceKey).HasMaxLength(64).IsRequired();
        builder.Property(x => x.IsLotOverride).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.LotOverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // The recall question ("who received this lot") is a lot-first lookup, so the lot leads.
        builder.Property(x => x.SubstitutionType).HasConversion<string>().HasMaxLength(24);

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.SubstitutedForMedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.SubstitutionReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.SubstitutionApprovedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.StockLotId);
        builder.HasIndex(x => x.DispenseId);
        builder.HasIndex(x => x.StockSourceKey).IsUnique().HasFilter("\"IsDeleted\" = false");

        builder.HasMany(x => x.Allocations).WithOne()
            .HasForeignKey(a => a.DispenseLineId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(x => x.DrewFromSeveralLots);
    }
}

/// <summary>
/// One lot's share of a dispense line (HIS-106). The lot leads the index, because the question these
/// rows exist to answer is the recall question -- "who received this lot" -- and a multi-lot line's
/// second lot appears nowhere else.
/// </summary>
public sealed class LotAllocationConfiguration : IEntityTypeConfiguration<LotAllocation>
{
    public void Configure(EntityTypeBuilder<LotAllocation> builder)
    {
        builder.ToTable("DispenseLineLotAllocations", "pharmacy");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.Rank).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany()
            .HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.StockLotId);
        builder.HasIndex(x => x.DispenseLineId);

        // One share per lot per line: two rows for the same lot would be a double issue of the same
        // stock, and the allocator never produces them.
        builder.HasIndex(x => new { x.DispenseLineId, x.StockLotId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
