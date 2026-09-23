using Microsoft.Extensions.Logging.Abstractions;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.Cds;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.HighAlert;
using GreenLand.Application.Features.Pharmacy.Outpatient;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Seeds the reference rows every pharmacy handler validates against. The handlers deliberately
/// reject inactive or unknown catalog values, so a test that skips this ends up asserting on the
/// reference check rather than on the behaviour under test.
/// </summary>
internal static class PharmacyTestData
{
    /// <summary>The decision-support seam the verify handler takes (HIS-087), wired on the fixture's context.</summary>
    internal static DecisionSupportGateway DecisionSupport(SqliteInMemoryFixture fixture) =>
        new(fixture.DbContext, NullLogger<DecisionSupportGateway>.Instance);

    internal static DecisionSupportGateway DecisionSupport(PostgresFixture fixture) =>
        new(fixture.DbContext, NullLogger<DecisionSupportGateway>.Instance);

    /// <summary>The governed presentation rules the verify handler takes (HIS-087).</summary>
    /// <summary>The return rules (HIS-093); with no row configured it resolves the built-in figures.</summary>
    internal static ReturnEligibilityPolicyResolver ReturnPolicies(SqliteInMemoryFixture fixture) => new(fixture.DbContext);

    internal static ReturnEligibilityPolicyResolver ReturnPolicies(PostgresFixture fixture) => new(fixture.DbContext);

    internal static CdsRuleResolver CdsRules(SqliteInMemoryFixture fixture) => new(fixture.DbContext);

    internal static CdsRuleResolver CdsRules(PostgresFixture fixture) => new(fixture.DbContext);

    /// <summary>The high-alert policy resolver the finalize handler takes (HIS-086), wired on the fixture's context.</summary>
    internal static HighAlertPolicyResolver HighAlertPolicies(SqliteInMemoryFixture fixture) => new(fixture.DbContext);

    internal static HighAlertPolicyResolver HighAlertPolicies(PostgresFixture fixture) => new(fixture.DbContext);

    /// <summary>The outpatient refill gate the finalize handler takes (HIS-083), wired on the fixture's context.</summary>
    internal static OutpatientRefillGate RefillGate(SqliteInMemoryFixture fixture, IDateTimeProvider clock) =>
        new(fixture.DbContext, new OutpatientDispensingPolicyResolver(fixture.DbContext), clock);

    internal static OutpatientRefillGate RefillGate(PostgresFixture fixture, IDateTimeProvider clock) =>
        new(fixture.DbContext, new OutpatientDispensingPolicyResolver(fixture.DbContext), clock);

    /// <summary>The reservation service the verify and finalize handlers take (HIS-074), wired on the fixture's context.</summary>
    internal static PharmacyReservationService Reservations(SqliteInMemoryFixture fixture, IDateTimeProvider clock) =>
        Reservations(fixture.DbContext, fixture.ConcurrencyLock, clock, fixture.DocumentNumberGenerator);

    internal static PharmacyReservationService Reservations(PostgresFixture fixture, IDateTimeProvider clock) =>
        Reservations(fixture.DbContext, fixture.ConcurrencyLock, clock, fixture.DocumentNumberGenerator);

    /// <summary>
    /// Wired on a bare context rather than a fixture, for tests that build several contexts over one
    /// connection to make two concurrent writers (HIS-128).
    /// </summary>
    internal static PharmacyReservationService Reservations(ApplicationDbContext db, IDateTimeProvider clock) =>
        Reservations(db, new NoOpInventoryConcurrencyLock(), clock, new DocumentNumberGenerator(db, clock));

    internal static DecisionSupportGateway DecisionSupport(ApplicationDbContext db) =>
        new(db, NullLogger<DecisionSupportGateway>.Instance);

    internal static CdsRuleResolver CdsRules(ApplicationDbContext db) => new(db);

    private static PharmacyReservationService Reservations(
        ApplicationDbContext db,
        IInventoryConcurrencyLock concurrencyLock,
        IDateTimeProvider clock,
        IDocumentNumberGenerator documentNumberGenerator) =>
        new(
            db,
            new InventoryStockGateway(db, concurrencyLock, clock, documentNumberGenerator),
            new PharmacyReservationPolicyResolver(db),
            new PharmacyUnitConversionService(db),
            new LotSelectionService(db, new PharmacyUnitConversionService(db), new LotSelectionPolicyResolver(db), new PharmaceuticalAcceptanceGate(db), new ColdChainGate(db), clock),
            clock,
            NullLogger<PharmacyReservationService>.Instance);

    internal sealed record Catalogs(Guid DoseFormId, Guid RouteId, Guid DoseUnitId, Guid ControlledCategoryId, Guid IngredientId);

    internal static Task<Catalogs> SeedCatalogsAsync(SqliteInMemoryFixture fixture) => SeedCatalogsAsync(fixture.DbContext);

    internal static Task<Catalogs> SeedCatalogsAsync(PostgresFixture fixture) => SeedCatalogsAsync(fixture.DbContext);

    internal static async Task<Catalogs> SeedCatalogsAsync(ApplicationDbContext db)
    {
        var doseForm = ClinicalCatalog.Create("dose-form", "Dose Forms", null, null, isSystem: true);
        var route = ClinicalCatalog.Create("route", "Routes", null, null, isSystem: true);
        var doseUnit = ClinicalCatalog.Create("dose-unit", "Dose Units", null, null, isSystem: true);
        var controlled = ClinicalCatalog.Create("controlled-category", "Controlled Categories", null, null, isSystem: true);
        var ingredient = ClinicalCatalog.Create("medication-ingredient", "Ingredients", null, null, isSystem: true);

        db.ClinicalCatalogs.AddRange(doseForm, route, doseUnit, controlled, ingredient);

        var tablet = ClinicalCatalogItem.Create(doseForm.Id, "TABLET", "Tablet");
        var oral = ClinicalCatalogItem.Create(route.Id, "PO", "Oral");
        var mg = ClinicalCatalogItem.Create(doseUnit.Id, "MG", "mg");
        var narcotic = ClinicalCatalogItem.Create(controlled.Id, "NARCOTIC", "Narcotic");
        var amoxicillin = ClinicalCatalogItem.Create(ingredient.Id, "AMOXICILLIN", "Amoxicillin");

        db.ClinicalCatalogItems.AddRange(tablet, oral, mg, narcotic, amoxicillin);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new Catalogs(tablet.Id, oral.Id, mg.Id, narcotic.Id, amoxicillin.Id);
    }

    internal static Task<MedicationConcept> SeedConceptAsync(SqliteInMemoryFixture fixture, Catalogs catalogs, string code = "AMOX-500") =>
        SeedConceptAsync(fixture.DbContext, catalogs, code);

    internal static async Task<MedicationConcept> SeedConceptAsync(ApplicationDbContext db, Catalogs catalogs, string code = "AMOX-500")
    {
        var concept = MedicationConcept.Create(code, "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);

        db.MedicationConcepts.Add(concept);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return concept;
    }

    /// <summary>
    /// A drug-type Inventory item, which is the only kind a pharmaceutical product may point at.
    /// The category and unit are shared across calls so a test can seed several items.
    /// </summary>
    internal static Task<Item> SeedDrugItemAsync(SqliteInMemoryFixture fixture, string code = "DRUG-1") => SeedDrugItemAsync(fixture.DbContext, code);

    internal static Task<Item> SeedDrugItemAsync(PostgresFixture fixture, string code = "DRUG-1") => SeedDrugItemAsync(fixture.DbContext, code);

    internal static async Task<Item> SeedDrugItemAsync(ApplicationDbContext db, string code = "DRUG-1")
    {
        var category = await db.ItemCategories.FirstOrDefaultAsync(c => c.Code == "PHARM");
        if (category is null)
        {
            category = ItemCategory.Create("PHARM", "Pharmaceuticals");
            db.ItemCategories.Add(category);
        }

        var uom = await db.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Code == "EA");
        if (uom is null)
        {
            uom = UnitOfMeasure.Create("EA", "Each");
            db.UnitsOfMeasure.Add(uom);
        }

        await db.SaveChangesAsync();

        var item = Item.Create(code, "Amoxicillin 500 mg capsule", category.Id, uom.Id, type: ItemType.Drug);

        db.Items.Add(item);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return item;
    }
}
