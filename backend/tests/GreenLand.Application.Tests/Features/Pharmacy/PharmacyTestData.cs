using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Seeds the reference rows every pharmacy handler validates against. The handlers deliberately
/// reject inactive or unknown catalog values, so a test that skips this ends up asserting on the
/// reference check rather than on the behaviour under test.
/// </summary>
internal static class PharmacyTestData
{
    internal sealed record Catalogs(Guid DoseFormId, Guid RouteId, Guid DoseUnitId, Guid ControlledCategoryId, Guid IngredientId);

    internal static async Task<Catalogs> SeedCatalogsAsync(SqliteInMemoryFixture fixture)
    {
        var doseForm = ClinicalCatalog.Create("dose-form", "Dose Forms", null, null, isSystem: true);
        var route = ClinicalCatalog.Create("route", "Routes", null, null, isSystem: true);
        var doseUnit = ClinicalCatalog.Create("dose-unit", "Dose Units", null, null, isSystem: true);
        var controlled = ClinicalCatalog.Create("controlled-category", "Controlled Categories", null, null, isSystem: true);
        var ingredient = ClinicalCatalog.Create("medication-ingredient", "Ingredients", null, null, isSystem: true);

        fixture.DbContext.ClinicalCatalogs.AddRange(doseForm, route, doseUnit, controlled, ingredient);

        var tablet = ClinicalCatalogItem.Create(doseForm.Id, "TABLET", "Tablet");
        var oral = ClinicalCatalogItem.Create(route.Id, "PO", "Oral");
        var mg = ClinicalCatalogItem.Create(doseUnit.Id, "MG", "mg");
        var narcotic = ClinicalCatalogItem.Create(controlled.Id, "NARCOTIC", "Narcotic");
        var amoxicillin = ClinicalCatalogItem.Create(ingredient.Id, "AMOXICILLIN", "Amoxicillin");

        fixture.DbContext.ClinicalCatalogItems.AddRange(tablet, oral, mg, narcotic, amoxicillin);

        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();

        return new Catalogs(tablet.Id, oral.Id, mg.Id, narcotic.Id, amoxicillin.Id);
    }

    internal static async Task<MedicationConcept> SeedConceptAsync(
        SqliteInMemoryFixture fixture, Catalogs catalogs, string code = "AMOX-500")
    {
        var concept = MedicationConcept.Create(code, "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);

        fixture.DbContext.MedicationConcepts.Add(concept);
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();

        return concept;
    }

    /// <summary>
    /// A drug-type Inventory item, which is the only kind a pharmaceutical product may point at.
    /// The category and unit are shared across calls so a test can seed several items.
    /// </summary>
    internal static async Task<Item> SeedDrugItemAsync(SqliteInMemoryFixture fixture, string code = "DRUG-1")
    {
        var category = await fixture.DbContext.ItemCategories.FirstOrDefaultAsync(c => c.Code == "PHARM");
        if (category is null)
        {
            category = ItemCategory.Create("PHARM", "Pharmaceuticals");
            fixture.DbContext.ItemCategories.Add(category);
        }

        var uom = await fixture.DbContext.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Code == "EA");
        if (uom is null)
        {
            uom = UnitOfMeasure.Create("EA", "Each");
            fixture.DbContext.UnitsOfMeasure.Add(uom);
        }

        await fixture.DbContext.SaveChangesAsync();

        var item = Item.Create(code, "Amoxicillin 500 mg capsule", category.Id, uom.Id, type: ItemType.Drug);

        fixture.DbContext.Items.Add(item);
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();

        return item;
    }
}
