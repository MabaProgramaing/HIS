using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for the hazardous and nutrition layer over compounding (spec §35, §36). Everything here
/// hangs off a compounding order or a preparation: the clinical parameters a batch was dosed against,
/// the containment checklist, the independent double check, and the governed nutrition configuration.
/// </summary>
public sealed class PreparationClinicalContextConfiguration : IEntityTypeConfiguration<PreparationClinicalContext>
{
    public void Configure(EntityTypeBuilder<PreparationClinicalContext> builder)
    {
        builder.ToTable("PreparationClinicalContexts", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.HeightCm).HasPrecision(6, 2);
        builder.Property(x => x.WeightKg).HasPrecision(6, 2);
        builder.Property(x => x.BodySurfaceAreaM2).HasPrecision(6, 3);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingOrder>().WithMany()
            .HasForeignKey(x => x.CompoundingOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VitalSigns>().WithMany()
            .HasForeignKey(x => x.SourceVitalSignsId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.BsaFormulaItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.VerifiedByUserId).OnDelete(DeleteBehavior.Restrict);

        // One context per order: two sets of patient parameters for the same batch is the ambiguity
        // this whole record exists to remove.
        builder.HasIndex(x => x.CompoundingOrderId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PreparationLabValueConfiguration : IEntityTypeConfiguration<PreparationLabValue>
{
    public void Configure(EntityTypeBuilder<PreparationLabValue> builder)
    {
        builder.ToTable("PreparationLabValues", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TestName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NumericValue).HasPrecision(18, 6);
        builder.Property(x => x.TextValue).HasMaxLength(500);
        builder.Property(x => x.Unit).HasMaxLength(64);
        builder.Property(x => x.IsAbnormal).IsRequired();

        builder.HasOne<PreparationClinicalContext>().WithMany()
            .HasForeignKey(x => x.PreparationClinicalContextId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<LaboratoryResult>().WithMany()
            .HasForeignKey(x => x.LaboratoryResultId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LabTestDefinition>().WithMany()
            .HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PreparationClinicalContextId);
    }
}

public sealed class PreparationSafetyCheckConfiguration : IEntityTypeConfiguration<PreparationSafetyCheck>
{
    public void Configure(EntityTypeBuilder<PreparationSafetyCheck> builder)
    {
        builder.ToTable("PreparationSafetyChecks", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.IsMandatory).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingOrder>().WithMany()
            .HasForeignKey(x => x.CompoundingOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.SafetyCheckItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.ConfirmedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompoundingOrderId, x.SafetyCheckItemId })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class PreparationVerificationCheckConfiguration : IEntityTypeConfiguration<PreparationVerificationCheck>
{
    public void Configure(EntityTypeBuilder<PreparationVerificationCheck> builder)
    {
        builder.ToTable("PreparationVerificationChecks", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Dimension).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.CheckedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne<CompoundedPreparation>().WithMany()
            .HasForeignKey(x => x.CompoundedPreparationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.CheckedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompoundedPreparationId, x.Dimension })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class NutritionComponentProfileConfiguration : IEntityTypeConfiguration<NutritionComponentProfile>
{
    public void Configure(EntityTypeBuilder<NutritionComponentProfile> builder)
    {
        builder.ToTable("NutritionComponentProfiles", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.KilocaloriesPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.MilliosmolesPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.MillilitresPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.Reference).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.NutritionComponentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.UnitItemId).OnDelete(DeleteBehavior.Restrict);

        // One active profile per component and unit; two would make the calculation depend on which
        // row was read.
        builder.HasIndex(x => new { x.NutritionComponentItemId, x.UnitItemId })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class NutritionOrderComponentConfiguration : IEntityTypeConfiguration<NutritionOrderComponent>
{
    public void Configure(EntityTypeBuilder<NutritionOrderComponent> builder)
    {
        builder.ToTable("NutritionOrderComponents", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 6).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne<CompoundingOrder>().WithMany()
            .HasForeignKey(x => x.CompoundingOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.NutritionComponentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.UnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany()
            .HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CompoundingOrderId);
    }
}
