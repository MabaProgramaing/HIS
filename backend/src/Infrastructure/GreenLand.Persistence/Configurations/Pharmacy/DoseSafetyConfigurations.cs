using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// The per-facility freshness rule (spec §20, §35; HIS-088). One active row per (facility, risk
/// class); absent rows fall back to the enterprise row and then to configuration.
/// </summary>
public sealed class PatientParameterFreshnessPolicyConfiguration : IEntityTypeConfiguration<PatientParameterFreshnessPolicy>
{
    public void Configure(EntityTypeBuilder<PatientParameterFreshnessPolicy> builder)
    {
        builder.ToTable("PatientParameterFreshnessPolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RiskClass).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.WeightMaxAgeDays).IsRequired();
        builder.Property(x => x.CreatinineMaxAgeDays).IsRequired();
        builder.Property(x => x.HepaticMaxAgeDays).IsRequired();
        builder.Property(x => x.AllowStaleOverride).IsRequired();
        builder.Property(x => x.RenalMethod).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.FacilityId, x.RiskClass })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"IsActive\" = true");
    }
}

/// <summary>
/// The kept calculation (spec §20; HIS-088). Deliberately append-only in practice: a calculation is
/// what was true at a moment, so a later one is a new row rather than an edit of the old.
/// </summary>
public sealed class DoseCalculationConfiguration : IEntityTypeConfiguration<DoseCalculation>
{
    public void Configure(EntityTypeBuilder<DoseCalculation> builder)
    {
        builder.ToTable("DoseCalculations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.CalculatedAt).IsRequired();
        builder.Property(x => x.BiologicalSex).HasMaxLength(24);
        builder.Property(x => x.InputsFresh).IsRequired();

        builder.Property(x => x.WeightKg).HasPrecision(8, 3);
        builder.Property(x => x.HeightCm).HasPrecision(8, 2);
        builder.Property(x => x.SerumCreatinineMgDl).HasPrecision(10, 3);
        builder.Property(x => x.BodySurfaceAreaM2).HasPrecision(6, 2);

        builder.Property(x => x.RenalMethod).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RenalMethodVersion).HasMaxLength(32);
        builder.Property(x => x.RenalFunctionMlMin).HasPrecision(8, 1);

        builder.Property(x => x.DosePerKg).HasPrecision(18, 4);
        builder.Property(x => x.MaxDosePerKg).HasPrecision(18, 4);
        builder.Property(x => x.DosePerKgPerDay).HasPrecision(18, 4);
        builder.Property(x => x.MaxDosePerKgPerDay).HasPrecision(18, 4);
        builder.Property(x => x.MaxSingleDose).HasPrecision(18, 4);
        builder.Property(x => x.DosePerBsa).HasPrecision(18, 4);
        builder.Property(x => x.MaxDosePerBsa).HasPrecision(18, 4);
        builder.Property(x => x.PaediatricOutcome).HasConversion<string>().HasMaxLength(24).IsRequired();

        builder.Property(x => x.ConcentrationMgPerMl).HasPrecision(18, 4);
        builder.Property(x => x.TotalVolumeMl).HasPrecision(10, 2);
        builder.Property(x => x.RateMlPerHour).HasPrecision(10, 2);
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyVerification>().WithMany().HasForeignKey(x => x.PharmacyVerificationId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CalculatedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PharmacyOrderId);
        builder.HasIndex(x => x.PharmacyVerificationId);
        builder.HasIndex(x => new { x.PatientId, x.CalculatedAt });
    }
}
