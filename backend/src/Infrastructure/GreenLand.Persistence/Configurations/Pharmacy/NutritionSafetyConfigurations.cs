using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The hard limits a TPN admixture may not breach (HIS-114, spec §36).</summary>
public sealed class NutritionSafetyLimitConfiguration : IEntityTypeConfiguration<NutritionSafetyLimit>
{
    public void Configure(EntityTypeBuilder<NutritionSafetyLimit> builder)
    {
        builder.ToTable("NutritionSafetyLimits", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.LimitType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.AccessRoute).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.MaximumValue).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Reference).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        // One ceiling per limit and route. Two ceilings for one thing is how the lower one quietly
        // stops being enforced.
        builder.HasIndex(x => new { x.LimitType, x.AccessRoute }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

/// <summary>
/// The governed factors that produced one bag's totals, as they stood when it was made (HIS-114).
/// </summary>
public sealed class PreparationNutritionFactorConfiguration : IEntityTypeConfiguration<PreparationNutritionFactor>
{
    public void Configure(EntityTypeBuilder<PreparationNutritionFactor> builder)
    {
        builder.ToTable("PreparationNutritionFactors", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ComponentName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.KilocaloriesPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.MilliosmolesPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.MillilitresPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.PrecipitationFactorPerUnit).HasPrecision(18, 6);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundedPreparation>().WithMany()
            .HasForeignKey(x => x.CompoundedPreparationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.NutritionComponentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.UnitItemId).OnDelete(DeleteBehavior.Restrict);

        // The profile is referenced, never required: it can be deleted or deactivated later, and the
        // snapshot has to outlive it -- that is the point of taking one.
        builder.HasOne<NutritionComponentProfile>().WithMany()
            .HasForeignKey(x => x.NutritionComponentProfileId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CompoundedPreparationId);
    }
}
