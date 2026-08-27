using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class AllergyConfiguration : IEntityTypeConfiguration<Allergy>
{
    public void Configure(EntityTypeBuilder<Allergy> builder)
    {
        builder.ToTable("Allergies", "emr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.PatientId).IsRequired();
        builder.Property(a => a.Category).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Allergen).HasMaxLength(300).IsRequired();
        builder.Property(a => a.ReactionDescription).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.Severity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Criticality).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.VerificationStatus).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.OnsetDate);
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.Property(a => a.RecordedBy).IsRequired();
        builder.Property(a => a.RecordedAt).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(a => a.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(a => a.RecordedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(a => a.AllergenItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(a => a.ReactionItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.PatientId, a.Status });
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
