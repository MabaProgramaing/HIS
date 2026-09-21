using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Pharmacist reconciliation at a care transition (spec §29; HIS-095).</summary>
public sealed class PharmacyReconciliationReviewConfiguration : IEntityTypeConfiguration<PharmacyReconciliationReview>
{
    public void Configure(EntityTypeBuilder<PharmacyReconciliationReview> builder)
    {
        builder.ToTable("PharmacyReconciliationReviews", "pharmacy");

        builder.Property(r => r.TransitionType).HasConversion<string>().HasMaxLength(40);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.HistorySource).HasConversion<string>().HasMaxLength(40);
        builder.Property(r => r.HistoryConfidence).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<GreenLand.Domain.Entities.Emr.Patient>()
            .WithMany()
            .HasForeignKey(r => r.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GreenLand.Domain.Entities.Emr.Encounter>()
            .WithMany()
            .HasForeignKey(r => r.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Items)
            .WithOne()
            .HasForeignKey(i => i.PharmacyReconciliationReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(PharmacyReconciliationReview.Items))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        // One open review per transition: a second admission reconciliation is the same review
        // continuing, not a second opinion.
        builder.HasIndex(r => new { r.PatientId, r.EncounterId, r.TransitionType, r.Status });
    }
}

public sealed class PharmacyReconciliationItemConfiguration : IEntityTypeConfiguration<PharmacyReconciliationItem>
{
    public void Configure(EntityTypeBuilder<PharmacyReconciliationItem> builder)
    {
        builder.ToTable("PharmacyReconciliationItems", "pharmacy");

        builder.Property(i => i.MedicationDisplay).IsRequired().HasMaxLength(400);
        builder.Property(i => i.Action).HasConversion<string>().HasMaxLength(30);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.Property(i => i.RowVersion).IsConcurrencyToken();

        builder.Ignore(i => i.IsOpenDiscrepancy);

        builder.HasOne<PrescriberClarification>()
            .WithMany()
            .HasForeignKey(i => i.PrescriberClarificationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalPharmacyIntervention>()
            .WithMany()
            .HasForeignKey(i => i.InterventionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.PharmacyReconciliationReviewId);
        builder.HasIndex(i => i.MedicationOrderId);
    }
}

/// <summary>The take-home supply for a discharge (spec §30; HIS-095).</summary>
public sealed class PharmacyDischargePlanConfiguration : IEntityTypeConfiguration<PharmacyDischargePlan>
{
    public void Configure(EntityTypeBuilder<PharmacyDischargePlan> builder)
    {
        builder.ToTable("PharmacyDischargePlans", "pharmacy");

        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<GreenLand.Domain.Entities.Emr.Patient>()
            .WithMany()
            .HasForeignKey(p => p.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GreenLand.Domain.Entities.Emr.DischargeSummary>()
            .WithMany()
            .HasForeignKey(p => p.DischargeSummaryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<PharmacyLocation>()
            .WithMany()
            .HasForeignKey(p => p.PharmacyLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Lines)
            .WithOne()
            .HasForeignKey(l => l.PharmacyDischargePlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(PharmacyDischargePlan.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        // One plan per encounter.
        builder.HasIndex(p => p.EncounterId).IsUnique();
        builder.HasIndex(p => p.Status);
    }
}

public sealed class PharmacyDischargeLineConfiguration : IEntityTypeConfiguration<PharmacyDischargeLine>
{
    public void Configure(EntityTypeBuilder<PharmacyDischargeLine> builder)
    {
        builder.ToTable("PharmacyDischargeLines", "pharmacy");

        builder.Property(l => l.MedicationDisplay).IsRequired().HasMaxLength(400);
        builder.Property(l => l.QuantityToSupply).HasPrecision(18, 4);
        builder.Property(l => l.Notes).HasMaxLength(2000);
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>()
            .WithMany()
            .HasForeignKey(l => l.PharmacyOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Dispense>()
            .WithMany()
            .HasForeignKey(l => l.DispenseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<CounselingRecord>()
            .WithMany()
            .HasForeignKey(l => l.CounselingRecordId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.PharmacyDischargePlanId);
    }
}
