using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class VitalSignsConfiguration : IEntityTypeConfiguration<VitalSigns>
{
    public void Configure(EntityTypeBuilder<VitalSigns> builder)
    {
        builder.ToTable("VitalSigns", "emr");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.PatientId).IsRequired();
        builder.Property(v => v.EncounterId).IsRequired();
        builder.Property(v => v.RecordedAt).IsRequired();
        builder.Property(v => v.TemperatureCelsius).HasPrecision(5, 2);
        builder.Property(v => v.SystolicBloodPressure);
        builder.Property(v => v.DiastolicBloodPressure);
        builder.Property(v => v.HeartRate);
        builder.Property(v => v.RespiratoryRate);
        builder.Property(v => v.OxygenSaturation).HasPrecision(5, 2);
        builder.Property(v => v.WeightKg).HasPrecision(6, 2);
        builder.Property(v => v.HeightCm).HasPrecision(6, 2);
        builder.Property(v => v.PainScore);
        builder.Property(v => v.BloodGlucose).HasPrecision(6, 2);
        builder.Property(v => v.ConsciousnessScore).HasMaxLength(64);
        builder.Property(v => v.Notes).HasMaxLength(2000);
        builder.Property(v => v.RecordedBy).IsRequired();

        builder.Property(v => v.EnteredInErrorReason).HasMaxLength(VitalSigns.MaxReasonLength);

        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>()
            .WithMany()
            .HasForeignKey(v => v.PatientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Encounter>()
            .WithMany()
            .HasForeignKey(v => v.EncounterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(v => v.RecordedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.ConsciousnessLevelItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.PatientId, v.RecordedAt });
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.EnteredInErrorReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.EnteredInErrorBy).OnDelete(DeleteBehavior.Restrict);

        // A reading is corrected once: the correction chain is linear.
        builder.HasOne<VitalSigns>().WithOne()
            .HasForeignKey<VitalSigns>(x => x.CorrectsVitalSignsId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CorrectsVitalSignsId).IsUnique().HasFilter("\"CorrectsVitalSignsId\" IS NOT NULL AND \"IsDeleted\" = false");

        builder.HasIndex(v => v.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
