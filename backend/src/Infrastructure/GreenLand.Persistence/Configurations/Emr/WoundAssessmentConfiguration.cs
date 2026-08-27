using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class WoundAssessmentConfiguration : IEntityTypeConfiguration<WoundAssessment>
{
    public void Configure(EntityTypeBuilder<WoundAssessment> builder)
    {
        builder.ToTable("WoundAssessments", "emr");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.PatientId).IsRequired();
        builder.Property(w => w.EncounterId);
        builder.Property(w => w.AnatomicalStructureId);
        builder.Property(w => w.Laterality).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(w => w.Location).HasMaxLength(300).IsRequired();
        builder.Property(w => w.WoundType).HasMaxLength(200).IsRequired();
        builder.Property(w => w.LengthCm).HasPrecision(6, 2);
        builder.Property(w => w.WidthCm).HasPrecision(6, 2);
        builder.Property(w => w.DepthCm).HasPrecision(6, 2);
        builder.Property(w => w.Stage).HasMaxLength(100);
        builder.Property(w => w.Appearance).HasMaxLength(1000);
        builder.Property(w => w.Exudate).HasMaxLength(500);
        builder.Property(w => w.Odor).HasMaxLength(200);
        builder.Property(w => w.SurroundingSkin).HasMaxLength(500);
        builder.Property(w => w.Pain);
        builder.Property(w => w.Treatment).HasMaxLength(1000);
        builder.Property(w => w.Dressing).HasMaxLength(500);
        builder.Property(w => w.FollowUpDate);
        builder.Property(w => w.AssessedBy).IsRequired();
        builder.Property(w => w.AssessedAt).IsRequired();

        builder.Property(w => w.CreatedAt).IsRequired();
        builder.Property(w => w.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(w => w.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(w => w.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AnatomicalStructure>().WithMany().HasForeignKey(w => w.AnatomicalStructureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(w => w.AssessedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.WoundTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.StageItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(w => new { w.PatientId, w.AssessedAt });
        builder.HasIndex(w => w.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
