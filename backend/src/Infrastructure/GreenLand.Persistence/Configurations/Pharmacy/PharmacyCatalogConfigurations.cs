using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Mappings for the pharmacy foundation and medication master (spec §4, §5, §6, §48). Every
/// reference column is a restricted foreign key: reference rows are deactivated rather than deleted,
/// so a historical medication record always resolves its labels (structured-data policy).
/// </summary>
public sealed class PharmacyLocationConfiguration : IEntityTypeConfiguration<PharmacyLocation>
{
    public void Configure(EntityTypeBuilder<PharmacyLocation> builder)
    {
        builder.ToTable("PharmacyLocations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.ServiceType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.WarehouseId).IsRequired();
        builder.Property(x => x.FulfillmentPriority).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.WarehouseLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResponsiblePharmacistUserId).OnDelete(DeleteBehavior.Restrict);

        // Per-weekday hours and the after-hours fallback (HIS-091). The fallback is Restrict: a
        // location other locations fall back to should not vanish out from under them.
        builder.HasMany(x => x.Hours).WithOne().HasForeignKey(h => h.PharmacyLocationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.AfterHoursFallbackLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.RequiresAfterHoursOverrideReason).IsRequired();

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.ServiceType, x.IsActive });
    }
}

public sealed class MedicationConceptConfiguration : IEntityTypeConfiguration<MedicationConcept>
{
    public void Configure(EntityTypeBuilder<MedicationConcept> builder)
    {
        builder.ToTable("MedicationConcepts", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.GenericNameEn).HasMaxLength(300).IsRequired();
        builder.Property(x => x.LotSelectionRule).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.GenericNameAr).HasMaxLength(300);
        builder.Property(x => x.StrengthDisplay).HasMaxLength(120);
        builder.Property(x => x.AntimicrobialLevel).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.DosingNotes).HasMaxLength(4000);
        builder.Property(x => x.StandardCode).HasMaxLength(64);
        builder.Property(x => x.CodingSystem).HasMaxLength(200);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DoseFormItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DefaultRouteItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TherapeuticClassItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.TherapeuticSubclassItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DefaultDoseUnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ControlledCategoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.LasaGroupItemId).OnDelete(DeleteBehavior.Restrict);

        // The oral form of the same agent (HIS-089); Restrict, because retiring the oral concept
        // should be a decision about the switch, not a silent break of it.
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.OralEquivalentConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.StorageConditionItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.PregnancyCategoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.DispensingUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationDefinition>().WithMany().HasForeignKey(x => x.MedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Ingredients).WithOne()
            .HasForeignKey(i => i.MedicationConceptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Routes).WithOne()
            .HasForeignKey(r => r.MedicationConceptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Synonyms).WithOne()
            .HasForeignKey(s => s.MedicationConceptId).OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Ingredients).HasField("_ingredients").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Routes).HasField("_routes").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Synonyms).HasField("_synonyms").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.GenericNameEn);
        builder.HasIndex(x => x.MedicationDefinitionId);
        builder.HasIndex(x => new { x.IsActive, x.IsControlled });
    }
}

public sealed class MedicationConceptIngredientConfiguration : IEntityTypeConfiguration<MedicationConceptIngredient>
{
    public void Configure(EntityTypeBuilder<MedicationConceptIngredient> builder)
    {
        builder.ToTable("MedicationConceptIngredients", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.StrengthValue).HasPrecision(18, 6);
        builder.Property(x => x.IsActiveIngredient).IsRequired();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.IngredientItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.StrengthUnitItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MedicationConceptId, x.IngredientItemId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.IngredientItemId);
    }
}

public sealed class MedicationConceptRouteConfiguration : IEntityTypeConfiguration<MedicationConceptRoute>
{
    public void Configure(EntityTypeBuilder<MedicationConceptRoute> builder)
    {
        builder.ToTable("MedicationConceptRoutes", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RouteItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MedicationConceptId, x.RouteItemId }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationSynonymConfiguration : IEntityTypeConfiguration<MedicationSynonym>
{
    public void Configure(EntityTypeBuilder<MedicationSynonym> builder)
    {
        builder.ToTable("MedicationSynonyms", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Term).HasMaxLength(300).IsRequired();
        builder.Property(x => x.LanguageCode).HasMaxLength(8);

        builder.HasIndex(x => x.Term);
        builder.HasIndex(x => new { x.MedicationConceptId, x.Term }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationProductConfiguration : IEntityTypeConfiguration<MedicationProduct>
{
    public void Configure(EntityTypeBuilder<MedicationProduct> builder)
    {
        builder.ToTable("MedicationProducts", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.BrandNameEn).HasMaxLength(300).IsRequired();
        builder.Property(x => x.BrandNameAr).HasMaxLength(300);
        builder.Property(x => x.UnitsPerPackage).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Barcode).HasMaxLength(64);
        builder.Property(x => x.GlobalTradeItemNumber).HasMaxLength(64);
        builder.Property(x => x.ManufacturerProductCode).HasMaxLength(64);
        builder.Property(x => x.AdministrationUnitsPerDispensingUnit).HasPrecision(18, 6);
        builder.Property(x => x.MarketAuthorizationNumber).HasMaxLength(64);
        builder.Property(x => x.SubstitutionAcceptability).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.SupplyPriority).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(x => x.ManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.PackageUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.DispensingUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.AdministrationUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationSubstitutionGroup>().WithMany().HasForeignKey(x => x.SubstitutionGroupId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.MedicationConceptId);
        builder.HasIndex(x => x.InventoryItemId);
        builder.HasIndex(x => x.Barcode);
        builder.HasIndex(x => x.SubstitutionGroupId);
    }
}

public sealed class MedicationSubstitutionGroupConfiguration : IEntityTypeConfiguration<MedicationSubstitutionGroup>
{
    public void Configure(EntityTypeBuilder<MedicationSubstitutionGroup> builder)
    {
        builder.ToTable("MedicationSubstitutionGroups", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class MedicationProductFacilityPreferenceConfiguration : IEntityTypeConfiguration<MedicationProductFacilityPreference>
{
    public void Configure(EntityTypeBuilder<MedicationProductFacilityPreference> builder)
    {
        builder.ToTable("MedicationProductFacilityPreferences", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MedicationProduct>().WithMany()
            .HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Facility>().WithMany()
            .HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        // The rule itself: one preferred product per concept per facility (spec §5.2, HIS-071).
        builder.HasIndex(x => new { x.MedicationConceptId, x.FacilityId }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.MedicationProductId);
    }
}

public sealed class FormularyEntryConfiguration : IEntityTypeConfiguration<FormularyEntry>
{
    public void Configure(EntityTypeBuilder<FormularyEntry> builder)
    {
        builder.ToTable("FormularyEntries", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.RequiresApproval).IsRequired();
        builder.Property(x => x.DecisionReference).HasMaxLength(200);
        builder.Property(x => x.RationaleNotes).HasMaxLength(4000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FormularyEntry>().WithMany()
            .HasForeignKey(x => x.SupersedesEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Restrictions).WithOne()
            .HasForeignKey(r => r.FormularyEntryId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Restrictions).HasField("_restrictions").UsePropertyAccessMode(PropertyAccessMode.Field);

        // The in-force lookup is "latest version for this concept covering today", so the index
        // leads with the concept and orders by the effective date.
        builder.HasIndex(x => new { x.MedicationConceptId, x.EffectiveFrom });
        builder.HasIndex(x => new { x.MedicationConceptId, x.Version }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Status);
    }
}

public sealed class FormularyRestrictionConfiguration : IEntityTypeConfiguration<FormularyRestriction>
{
    public void Configure(EntityTypeBuilder<FormularyRestriction> builder)
    {
        builder.ToTable("FormularyRestrictions", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RestrictionType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RequiredPrivilegeCode).HasMaxLength(64);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.SpecialtyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.PatientTypeItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DiagnosisDefinition>().WithMany().HasForeignKey(x => x.IndicationDiagnosisId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.FormularyEntryId);
    }
}

public sealed class MedicationAlternativeConfiguration : IEntityTypeConfiguration<MedicationAlternative>
{
    public void Configure(EntityTypeBuilder<MedicationAlternative> builder)
    {
        builder.ToTable("MedicationAlternatives", "pharmacy");

        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasKey(x => x.Id);

        builder.Property(x => x.AlternativeType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Rank).IsRequired();
        builder.Property(x => x.RequiresPrescriberApproval).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.AlternativeConceptId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MedicationConceptId, x.AlternativeConceptId, x.AlternativeType })
            .IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
