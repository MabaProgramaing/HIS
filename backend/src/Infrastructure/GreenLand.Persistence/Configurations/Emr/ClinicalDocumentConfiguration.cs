using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class ClinicalDocumentConfiguration : IEntityTypeConfiguration<ClinicalDocument>
{
    public void Configure(EntityTypeBuilder<ClinicalDocument> builder)
    {
        builder.ToTable("ClinicalDocuments", "emr");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.PatientId).IsRequired();
        builder.Property(d => d.EncounterId);
        builder.Property(d => d.DocumentType).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(d => d.FileName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.FileSizeBytes).IsRequired();
        builder.Property(d => d.Checksum).HasMaxLength(128).IsRequired();
        builder.Property(d => d.StorageProvider).HasMaxLength(50).IsRequired();
        builder.Property(d => d.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(d => d.DocumentDate);
        builder.Property(d => d.UploadedAt).IsRequired();
        builder.Property(d => d.UploadedBy).IsRequired();
        builder.Property(d => d.SourceFacility).HasMaxLength(200);
        builder.Property(d => d.SourceProvider).HasMaxLength(200);
        builder.Property(d => d.Department).HasMaxLength(200);
        builder.Property(d => d.Description).HasMaxLength(1000);
        builder.Property(d => d.ConfidentialityLevel).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.DiagnosisId);
        builder.Property(d => d.RelatedEntityType).HasMaxLength(50);
        builder.Property(d => d.RelatedEntityId);
        builder.Property(d => d.VerificationStatus).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.VerifiedBy);
        builder.Property(d => d.VerifiedAt);

        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(d => d.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(d => d.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Diagnosis>().WithMany().HasForeignKey(d => d.DiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UploadedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.VerifiedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.PatientId, d.DocumentType });
        builder.HasIndex(d => d.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
