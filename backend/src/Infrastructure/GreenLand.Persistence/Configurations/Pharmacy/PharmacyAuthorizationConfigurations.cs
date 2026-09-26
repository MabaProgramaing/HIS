using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Pharmacy's side of a decision somebody else makes (spec §3.2, §3.3, §6; HIS-085). The platform's
/// instance and task ids are plain columns, not foreign keys: pharmacy points at the workflow
/// platform, it does not own rows in it, and a foreign key would make the two schemas one.
/// </summary>
public sealed class PharmacyAuthorizationRequestConfiguration : IEntityTypeConfiguration<PharmacyAuthorizationRequest>
{
    public void Configure(EntityTypeBuilder<PharmacyAuthorizationRequest> builder)
    {
        builder.ToTable("PharmacyAuthorizationRequests", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RequestedFormularyStatus).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.RequestVersion).IsRequired();
        builder.Property(x => x.RationaleNote).HasMaxLength(2000);
        builder.Property(x => x.DecisionReason).HasMaxLength(2000);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.WasEmergencyOverride).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ClinicalRationaleItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OverriddenByUserId).OnDelete(DeleteBehavior.Restrict);

        // "Is this order authorized" and "what is waiting on the committee" are the two reads.
        builder.HasIndex(x => new { x.PharmacyOrderId, x.Status });
        builder.HasIndex(x => new { x.Kind, x.Status });
        builder.HasIndex(x => x.WorkflowInstanceId);
        builder.HasIndex(x => x.RequestedByUserId);
    }
}
