using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> builder)
    {
        builder.ToTable("Assessments", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.PatientId).IsRequired();
        builder.Property(a => a.EncounterId);
        builder.Property(a => a.AssessmentType).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Score).HasPrecision(9, 2);
        builder.Property(a => a.Interpretation).HasMaxLength(200);
        builder.Property(a => a.Findings).HasMaxLength(2000).IsRequired();
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.Property(a => a.AssessedBy).IsRequired();
        builder.Property(a => a.AssessedAt).IsRequired();

        builder.Property(a => a.EnteredInErrorReason).HasMaxLength(Assessment.MaxReasonLength);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(a => a.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(a => a.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(a => a.AssessedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.AssessmentTypeItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.PatientId, a.AssessedAt });
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.EnteredInErrorReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.EnteredInErrorBy).OnDelete(DeleteBehavior.Restrict);

        // A reading is corrected once: the correction chain is linear.
        builder.HasOne<Assessment>().WithOne()
            .HasForeignKey<Assessment>(x => x.CorrectsAssessmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CorrectsAssessmentId).IsUnique().HasFilter("\"CorrectsAssessmentId\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
