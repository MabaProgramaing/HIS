using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Mapping for clinical pharmacy interventions (spec §32, §48).</summary>
public sealed class ClinicalPharmacyInterventionConfiguration : IEntityTypeConfiguration<ClinicalPharmacyIntervention>
{
    public void Configure(EntityTypeBuilder<ClinicalPharmacyIntervention> builder)
    {
        builder.ToTable("ClinicalPharmacyInterventions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.InterventionType).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Recommendation).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RaisedAt).IsRequired();
        builder.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.PrescriberResponse).HasMaxLength(2000);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PharmacistUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PrescriberUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RespondedByUserId).OnDelete(DeleteBehavior.Restrict);

        // The two questions the reports ask: what is still waiting for a prescriber, and how the mix
        // breaks down by type (spec §46.2).
        builder.HasIndex(x => new { x.Outcome, x.RaisedAt });
        builder.HasIndex(x => new { x.InterventionType, x.Outcome });
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.PharmacyOrderId);
    }
}
