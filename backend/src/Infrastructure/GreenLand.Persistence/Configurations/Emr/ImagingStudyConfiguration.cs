using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ImagingStudyConfiguration : IEntityTypeConfiguration<ImagingStudy>
{
    public void Configure(EntityTypeBuilder<ImagingStudy> builder)
    {
        builder.ToTable("ImagingStudies", "emr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.PatientId).IsRequired();
        builder.Property(s => s.EncounterId);
        builder.Property(s => s.ClinicalOrderId);
        builder.Property(s => s.Modality).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(s => s.BodyPart).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Laterality).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.RequestedAt);
        builder.Property(s => s.PerformedAt);
        builder.Property(s => s.OrderingProviderId).IsRequired();
        builder.Property(s => s.Indication).HasMaxLength(1000).IsRequired();
        builder.Property(s => s.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.Report).HasMaxLength(4000);
        builder.Property(s => s.Impression).HasMaxLength(2000);
        builder.Property(s => s.Findings).HasMaxLength(2000);
        builder.Property(s => s.RelatedDiagnosisId);
        builder.Property(s => s.ExternalImageReference).HasMaxLength(500);
        builder.Property(s => s.IsExternal).IsRequired();
        builder.Property(s => s.SourceFacility).HasMaxLength(300);
        builder.Property(s => s.StudyInstanceUid).HasMaxLength(128);
        builder.Property(s => s.SeriesInstanceUid).HasMaxLength(128);
        builder.Property(s => s.SopInstanceUid).HasMaxLength(128);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(s => s.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(s => s.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalOrder>().WithMany().HasForeignKey(s => s.ClinicalOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.OrderingProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.RadiologistId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Diagnosis>().WithMany().HasForeignKey(s => s.RelatedDiagnosisId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RadiologyStudyDefinition>().WithMany()
            .HasForeignKey(x => x.RadiologyStudyDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.PatientId, s.Status });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
