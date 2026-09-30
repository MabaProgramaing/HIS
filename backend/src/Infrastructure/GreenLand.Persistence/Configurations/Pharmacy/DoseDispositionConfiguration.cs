using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// One administration event as pharmacy sees it (spec §25, §27; HIS-094). One row per EMR
/// administration: the unique index is what makes a replayed event a no-op.
/// </summary>
public sealed class DoseDispositionConfiguration : IEntityTypeConfiguration<DoseDisposition>
{
    public void Configure(EntityTypeBuilder<DoseDisposition> builder)
    {
        builder.ToTable("DoseDispositions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ScheduledAt).IsRequired();
        builder.Property(x => x.RecordedAt).IsRequired();
        builder.Property(x => x.AdministrationStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Action).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.NeedsReconciliation);

        builder.HasOne<MedicationAdministration>().WithMany().HasForeignKey(x => x.MedicationAdministrationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ActionByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyReturn>().WithMany().HasForeignKey(x => x.PharmacyReturnId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.MedicationAdministrationId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.PharmacyOrderId, x.ScheduledAt });
        builder.HasIndex(x => x.Action);
    }
}
