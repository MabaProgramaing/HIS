using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Outpatient prescriptions, their fills and the policy the refill rules read (spec §13; HIS-083).
/// </summary>
public sealed class OutpatientDispensingPolicyConfiguration : IEntityTypeConfiguration<OutpatientDispensingPolicy>
{
    public void Configure(EntityTypeBuilder<OutpatientDispensingPolicy> builder)
    {
        builder.ToTable("OutpatientDispensingPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RefillTolerancePercent).IsRequired();
        builder.Property(x => x.DuplicateWindowDays).IsRequired();
        builder.Property(x => x.DefaultValidityDaysValue).IsRequired();
        builder.Property(x => x.MaxRefills).IsRequired();
        builder.Property(x => x.AllowPharmacistOverride).IsRequired();
        builder.Property(x => x.AllowExternalPrescriptionEntry).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        // One row per facility, and one enterprise row with no facility at all.
        builder.HasIndex(x => x.FacilityId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class OutpatientPrescriptionConfiguration : IEntityTypeConfiguration<OutpatientPrescription>
{
    public void Configure(EntityTypeBuilder<OutpatientPrescription> builder)
    {
        builder.ToTable("OutpatientPrescriptions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.QuantityPerFill).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RefillsAllowed).IsRequired();
        builder.Property(x => x.FillsUsed).IsRequired();
        builder.Property(x => x.IsExternal).IsRequired();
        builder.Property(x => x.ExternalPrescriberName).HasMaxLength(200);
        builder.Property(x => x.ExternalPrescriberLicence).HasMaxLength(100);
        builder.Property(x => x.ExternalDocumentReference).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);

        // One prescription per pharmacy order.
        builder.HasIndex(x => x.PharmacyOrderId).IsUnique().HasFilter("\"IsDeleted\" = false");

        // The duplicate check asks "this patient, this medicine, recently" -- the shape of this index.
        builder.HasIndex(x => new { x.PatientId, x.MedicationConceptId, x.Status });
    }
}

public sealed class OutpatientPrescriptionFillConfiguration : IEntityTypeConfiguration<OutpatientPrescriptionFill>
{
    public void Configure(EntityTypeBuilder<OutpatientPrescriptionFill> builder)
    {
        builder.ToTable("OutpatientPrescriptionFills", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FillNumber).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.OverriddenBlock).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<OutpatientPrescription>().WithMany()
            .HasForeignKey(x => x.OutpatientPrescriptionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.FilledByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // One fill per dispense: a dispense supplies a prescription once.
        builder.HasIndex(x => x.DispenseId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.OutpatientPrescriptionId, x.FillNumber });
    }
}
