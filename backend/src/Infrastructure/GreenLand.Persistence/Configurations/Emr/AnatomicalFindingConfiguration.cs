using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class AnatomicalFindingConfiguration : IEntityTypeConfiguration<AnatomicalFinding>
{
    public void Configure(EntityTypeBuilder<AnatomicalFinding> builder)
    {
        builder.ToTable("AnatomicalFindings", "emr");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.PatientId).IsRequired();
        builder.Property(f => f.EncounterId);
        builder.Property(f => f.AnatomicalStructureId).IsRequired();
        builder.Property(f => f.Laterality).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(f => f.Position).HasMaxLength(200);
        builder.Property(f => f.Surface).HasMaxLength(200);
        builder.Property(f => f.Depth).HasMaxLength(100);
        builder.Property(f => f.FindingCategory).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(f => f.FindingType).HasMaxLength(200).IsRequired();
        builder.Property(f => f.Description).HasMaxLength(2000).IsRequired();
        builder.Property(f => f.ClinicianNotes).HasMaxLength(4000);
        builder.Property(f => f.Severity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(f => f.ClinicalStatus).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(f => f.VerificationStatus).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(f => f.OnsetDate);
        builder.Property(f => f.ResolutionDate);

        builder.OwnsOne(f => f.Code, code =>
        {
            code.Property(c => c.System).HasColumnName("CodeSystem").HasMaxLength(200);
            code.Property(c => c.Code).HasColumnName("Code").HasMaxLength(64);
            code.Property(c => c.Display).HasColumnName("CodeDisplay").HasMaxLength(300);
            code.Property(c => c.SystemVersion).HasColumnName("CodeSystemVersion").HasMaxLength(32);
        });

        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(f => f.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(f => f.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AnatomicalStructure>()
            .WithMany()
            .HasForeignKey(f => f.AnatomicalStructureId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Diagnosis>()
            .WithMany()
            .HasForeignKey(f => f.SuspectedDiagnosisId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Diagnosis>()
            .WithMany()
            .HasForeignKey(f => f.ConfirmedDiagnosisId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(f => f.Author)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(f => f.FindingTypeItemId).OnDelete(DeleteBehavior.Restrict);

        // "Every patient with a fracture" reads by finding type; without this it is a table scan.
        builder.HasIndex(f => f.FindingTypeItemId);

        // Injury measures (Al-Rahma "Injury Details"): pain 0-10 is enforced by the domain and again
        // here, so a row written around the entity cannot hold an 11.
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_AnatomicalFindings_PainScore_Range", "\"PainScore\" IS NULL OR \"PainScore\" BETWEEN 0 AND 10"));

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(f => f.RangeOfMotionItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(f => f.RangeOfMotionItemId);

        builder.HasIndex(f => new { f.PatientId, f.AnatomicalStructureId });
        builder.HasIndex(f => f.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
