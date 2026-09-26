using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The governed patient education documents and their approved revisions (HIS-119, spec §31).</summary>
public sealed class PatientLeafletConfiguration : IEntityTypeConfiguration<PatientLeaflet>
{
    public void Configure(EntityTypeBuilder<PatientLeaflet> builder)
    {
        builder.ToTable("PatientLeaflets", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Language).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.Specificity);

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.TherapeuticClassItemId).OnDelete(DeleteBehavior.Restrict);

        // One leaflet per subject per language, so "which leaflet" is never a question at the counter.
        builder.HasIndex(x => new { x.MedicationConceptId, x.Language })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"MedicationConceptId\" IS NOT NULL");

        builder.HasIndex(x => new { x.TherapeuticClassItemId, x.Language })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"TherapeuticClassItemId\" IS NOT NULL");
    }
}

public sealed class PatientLeafletVersionConfiguration : IEntityTypeConfiguration<PatientLeafletVersion>
{
    public void Configure(EntityTypeBuilder<PatientLeafletVersion> builder)
    {
        builder.ToTable("PatientLeafletVersions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsHandOverable);

        builder.HasOne<PatientLeaflet>().WithMany()
            .HasForeignKey(x => x.PatientLeafletId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyAttachment>().WithMany()
            .HasForeignKey(x => x.PharmacyAttachmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PatientLeafletId, x.Version })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(x => new { x.PatientLeafletId, x.Status });
    }
}
