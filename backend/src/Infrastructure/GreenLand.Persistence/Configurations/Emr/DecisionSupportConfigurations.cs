using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

// The decision-support knowledge base (spec §61, §62): pharmacy-owned reference data the rule
// engine evaluates against.

public sealed class DrugInteractionRuleConfiguration : IEntityTypeConfiguration<DrugInteractionRule>
{
    public void Configure(EntityTypeBuilder<DrugInteractionRule> builder)
    {
        builder.ToTable("DrugInteractionRules", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LeftLabel).IsRequired().HasMaxLength(200);
        builder.Property(x => x.RightLabel).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Effect).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.Management).HasMaxLength(1000);
        builder.Property(x => x.Source).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Severity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.LeftMedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.RightMedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.LeftTherapeuticClassItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RightTherapeuticClassItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class AllergyCrossReactivityRuleConfiguration : IEntityTypeConfiguration<AllergyCrossReactivityRule>
{
    public void Configure(EntityTypeBuilder<AllergyCrossReactivityRule> builder)
    {
        builder.ToTable("AllergyCrossReactivityRules", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AllergenLabel).IsRequired().HasMaxLength(200);
        builder.Property(x => x.MedicationLabel).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.Source).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Severity).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.AllergenItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TherapeuticClassItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.MedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AllergenItemId, x.IsActive });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationDoseRuleConfiguration : IEntityTypeConfiguration<MedicationDoseRule>
{
    public void Configure(EntityTypeBuilder<MedicationDoseRule> builder)
    {
        builder.ToTable("MedicationDoseRules", "emr");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MedicationLabel).IsRequired().HasMaxLength(200);
        builder.Property(x => x.DoseUnitLabel).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Source).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Route).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.MinSingleDose).HasPrecision(18, 4);
        builder.Property(x => x.MaxSingleDose).HasPrecision(18, 4);
        builder.Property(x => x.MaxSingleDosePerKg).HasPrecision(18, 4);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.MedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DoseUnitItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MedicationDefinitionId, x.IsActive });
        builder.HasIndex(x => x.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
