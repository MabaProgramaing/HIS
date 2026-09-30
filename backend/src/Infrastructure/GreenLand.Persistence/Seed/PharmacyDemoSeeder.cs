using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Development-only demonstration <b>activity</b> for the pharmacy module (HIS-131): stock on the
/// shelf, a ward floor-stock list, an emergency kit, a queue caught mid-shift, a controlled register
/// with movements and an outstanding authorization, and a recall being worked. Without it every
/// pharmacy board renders correctly and shows nothing, which is indistinguishable from broken.
///
/// <para>
/// <b>What this is not.</b> It is not reference data and it does not duplicate any.
/// <see cref="PharmacyReferenceSeeder"/> already owns pharmacy's own vocabularies -- dose forms,
/// controlled categories, reason lists -- and <see cref="PharmacyLabelTemplateSeeder"/> owns the
/// label templates. The <b>route</b> vocabulary belongs to neither: it lives in the shared clinical
/// catalogue owned by <see cref="ClinicalReferenceSeeder"/>, deliberately, so that a route means the
/// same thing to the prescriber and to the pharmacist. So this seeder depends on <b>both</b>, looks
/// every one of them up by code, and creates no vocabulary row of its own. If a catalogue item it
/// needs is missing it does nothing at all, rather than inventing a second definition of a governed
/// concept -- which is the one failure a demo seeder could leave behind permanently.
/// </para>
///
/// <para>
/// <b>The Production guard, and why it is here as well as at the call site.</b> <c>Program.cs</c>
/// already gates <see cref="InventorySeeder"/> behind <c>IsDevelopment()</c> and this seeder is
/// called from inside that same block -- the existing mechanism, not a second one. The check below
/// is not a rival to it: a call-site <c>if</c> protects the application's own startup and nothing
/// else, while this refuses whoever calls it. Reference data can safely reach a live hospital;
/// invented patients, invented controlled-drug movements and an invented recall cannot, and a guard
/// that lives only at one call site is one refactor away from not existing.
/// </para>
///
/// <para>
/// <b>Idempotent per row, like every seeder here.</b> Each block looks for its natural key first and
/// returns the existing row untouched, so re-running on every dev boot changes nothing the second
/// time and a hospital's edits to a demo row survive. Blocks whose prerequisites are absent are
/// skipped, never faked.
/// </para>
/// </summary>
public static class PharmacyDemoSeeder
{
    /// <summary>The environment name this refuses to run under, compared case-insensitively.</summary>
    public const string ForbiddenEnvironment = "Production";

    // Natural keys. Every one of these is the idempotency check for its block.
    private const string WardCode = "DEMO-W1";
    private const string WarehouseCode = "PH-DEMO";
    private const string MainPharmacyCode = "PH-DEMO-MAIN";
    private const string SatellitePharmacyCode = "PH-DEMO-WARD";
    private const string KitTemplateCode = "DEMO-CRASH";
    private const string KitCode = "DEMO-CRASH-01";

    /// <param name="environmentName">
    /// The host's environment name. Taken as a string rather than <c>IHostEnvironment</c> so that
    /// <c>GreenLand.Persistence</c> does not grow a dependency on the hosting abstractions for one
    /// comparison -- the name is all the decision needs.
    /// </param>
    public static async Task SeedAsync(
        ApplicationDbContext dbContext, string environmentName, CancellationToken cancellationToken = default)
    {
        if (string.Equals(environmentName, ForbiddenEnvironment, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "PharmacyDemoSeeder writes invented patients, controlled-drug movements and a recall. "
                + "It must never run against a live hospital.");
        }

        var catalogs = await ReadCatalogAsync(dbContext, cancellationToken);

        if (catalogs is null)
        {
            // One of the two reference seeders has not run. Inventing a dose form or a route here
            // would create a second definition of a governed concept, which is the one thing this
            // seeder must not do -- so it does nothing instead.
            return;
        }

        var ward = await WardAsync(dbContext, cancellationToken);
        var warehouse = await WarehouseAsync(dbContext, cancellationToken);
        var (mainPharmacy, satellite) = await PharmaciesAsync(dbContext, warehouse, cancellationToken);
        var items = await ItemsAsync(dbContext, cancellationToken);
        var products = await MedicationsAsync(dbContext, catalogs, items, cancellationToken);

        await StockOnHandAsync(dbContext, items, cancellationToken);
        await FloorStockAsync(dbContext, ward, satellite, warehouse, cancellationToken);
        await KitAsync(dbContext, mainPharmacy, ward, cancellationToken);

        var prescriber = await PrescriberAsync(dbContext, cancellationToken);
        await QueueAsync(dbContext, products, prescriber, cancellationToken);
        await ControlledActivityAsync(dbContext, mainPharmacy, products, prescriber, cancellationToken);
        await RecallAsync(dbContext, items, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // ---- Reference data this seeder depends on and never creates ---------------------------------

    /// <param name="ControlledCategoryId">
    /// Null when the hospital has no controlled-drug categories on file. `MedicationConcept` refuses
    /// to be controlled without one -- correctly -- so the demo medication is seeded uncontrolled
    /// rather than having a category invented for it, and the register block finds nothing to write.
    /// </param>
    private sealed record Catalog(Guid DoseFormId, Guid RouteId, Guid? ControlledCategoryId);

    private static async Task<Catalog?> ReadCatalogAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var doseForm = await ItemIdAsync(db, "dose-form", "TABLET", ct);
        var route = await ItemIdAsync(db, "route", "PO", ct);
        var controlled = await ItemIdAsync(db, "controlled-category", "NARCOTIC", ct);

        return doseForm is { } form && route is { } byRoute ? new Catalog(form, byRoute, controlled) : null;
    }

    private static async Task<Guid?> ItemIdAsync(ApplicationDbContext db, string catalog, string code, CancellationToken ct)
    {
        var catalogId = await db.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == catalog)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);

        if (catalogId is null)
            return null;

        return await db.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId && i.Code == code)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(ct);
    }

    // ---- Places ------------------------------------------------------------------------------------

    private static async Task<Ward> WardAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var existing = await db.Wards.FirstOrDefaultAsync(w => w.Code == WardCode, ct);

        if (existing is not null)
            return existing;

        var ward = Ward.Create(WardCode, "Demo Medical Ward", "جناح باطني تجريبي");
        db.Wards.Add(ward);
        await db.SaveChangesAsync(ct);
        return ward;
    }

    private static async Task<Warehouse> WarehouseAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var existing = await db.Warehouses.FirstOrDefaultAsync(w => w.Code == WarehouseCode, ct);

        if (existing is not null)
            return existing;

        var warehouse = Warehouse.Create(WarehouseCode, "Demo Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync(ct);
        return warehouse;
    }

    private static async Task<(PharmacyLocation Main, PharmacyLocation Satellite)> PharmaciesAsync(
        ApplicationDbContext db, Warehouse warehouse, CancellationToken ct)
    {
        var main = await db.PharmacyLocations.FirstOrDefaultAsync(l => l.Code == MainPharmacyCode, ct);

        if (main is null)
        {
            main = PharmacyLocation.Create(
                MainPharmacyCode, "Demo Main Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id,
                nameAr: "الصيدلية الرئيسية التجريبية", operatesAroundTheClock: true, allowsControlledDrugs: true);
            db.PharmacyLocations.Add(main);
        }

        var satellite = await db.PharmacyLocations.FirstOrDefaultAsync(l => l.Code == SatellitePharmacyCode, ct);

        if (satellite is null)
        {
            satellite = PharmacyLocation.Create(
                SatellitePharmacyCode, "Demo Ward Satellite", PharmacyServiceType.Inpatient, warehouse.Id,
                nameAr: "صيدلية الجناح التجريبية");
            db.PharmacyLocations.Add(satellite);
        }

        await db.SaveChangesAsync(ct);
        return (main, satellite);
    }

    // ---- The things on the shelf -------------------------------------------------------------------

    private sealed record DemoItem(Item Item, string Lot, DateOnly Expiry);

    private static async Task<IReadOnlyList<DemoItem>> ItemsAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var category = await db.ItemCategories.FirstOrDefaultAsync(c => c.Code == "MED", ct)
                       ?? await db.ItemCategories.FirstOrDefaultAsync(ct);

        var unit = await db.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Code == "EA", ct)
                   ?? await db.UnitsOfMeasure.FirstOrDefaultAsync(ct);

        if (category is null || unit is null)
        {
            // Inventory owns item categories and units of measure, and InventorySeeder has just run
            // inside this same Development-only block. Creating a second "Each" here would be the
            // duplicate-vocabulary mistake in another module's master data, so the shelf stays empty
            // instead and every block that needs a product is skipped with it.
            return [];
        }

        var wanted = new (string Code, string Name, string Lot, int ExpiryInDays)[]
        {
            ("DEMO-AMOX", "Amoxicillin 500 mg capsule", "AMX-2601", 300),
            ("DEMO-PARA", "Paracetamol 1 g infusion", "PAR-2602", 200),
            ("DEMO-MORPH", "Morphine 10 mg/mL ampoule", "MOR-2603", 400),
            ("DEMO-VANC", "Vancomycin 1 g vial", "VAN-2604", 45),
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = new List<DemoItem>();

        foreach (var (code, name, lot, expiryInDays) in wanted)
        {
            var item = await db.Items.FirstOrDefaultAsync(i => i.Code == code, ct);

            if (item is null)
            {
                item = Item.Create(
                    code, name, category.Id, unit.Id,
                    lotTrackingRequired: true, expiryTrackingRequired: true, type: ItemType.Drug);
                db.Items.Add(item);
                await db.SaveChangesAsync(ct);
            }

            result.Add(new DemoItem(item, lot, today.AddDays(expiryInDays)));
        }

        return result;
    }

    private sealed record DemoProduct(MedicationConcept Concept, MedicationProduct Product);

    private static async Task<IReadOnlyList<DemoProduct>> MedicationsAsync(
        ApplicationDbContext db, Catalog catalog, IReadOnlyList<DemoItem> items, CancellationToken ct)
    {
        if (items.Count == 0)
            return [];

        var wanted = new (string Code, string Generic, string Brand, bool Controlled, bool HighAlert)[]
        {
            ("DEMO-AMOX-500", "Amoxicillin", "Demoxil", false, false),
            ("DEMO-PARA-1G", "Paracetamol", "Demofen", false, false),
            ("DEMO-MORPH-10", "Morphine", "Demorphine", true, true),
            ("DEMO-VANC-1G", "Vancomycin", "Demomycin", false, true),
        };

        var result = new List<DemoProduct>();

        for (var i = 0; i < wanted.Length && i < items.Count; i++)
        {
            var (code, generic, brand, controlled, highAlert) = wanted[i];

            // The entity refuses to be controlled without a category, which is right: a controlled
            // drug with no schedule is not a record anybody could act on. If the vocabulary is not
            // there, the demo medicine is seeded uncontrolled rather than given an invented one.
            var controlledCategory = controlled ? catalog.ControlledCategoryId : null;

            var concept = await db.MedicationConcepts.FirstOrDefaultAsync(c => c.Code == code, ct);

            if (concept is null)
            {
                concept = MedicationConcept.Create(
                    code, generic, catalog.DoseFormId, catalog.RouteId,
                    isControlled: controlledCategory is not null,
                    controlledCategoryItemId: controlledCategory,
                    isHighAlert: highAlert);
                db.MedicationConcepts.Add(concept);
                await db.SaveChangesAsync(ct);
            }

            var productCode = code + "-P";
            var product = await db.MedicationProducts.FirstOrDefaultAsync(p => p.Code == productCode, ct);

            if (product is null)
            {
                product = MedicationProduct.Create(concept.Id, productCode, brand, items[i].Item.Id, 1m);
                db.MedicationProducts.Add(product);
                await db.SaveChangesAsync(ct);
            }

            result.Add(new DemoProduct(concept, product));
        }

        return result;
    }

    private static async Task StockOnHandAsync(ApplicationDbContext db, IReadOnlyList<DemoItem> items, CancellationToken ct)
    {
        foreach (var demo in items)
        {
            var exists = await db.StockLots.AnyAsync(l => l.ItemId == demo.Item.Id && l.LotNumber == demo.Lot, ct);

            if (exists)
                continue;

            db.StockLots.Add(StockLot.Create(demo.Item.Id, demo.Lot, demo.Expiry));
        }

        await db.SaveChangesAsync(ct);
    }

    // ---- The ward's own shelf ----------------------------------------------------------------------

    private static async Task FloorStockAsync(
        ApplicationDbContext db, Ward ward, PharmacyLocation satellite, Warehouse warehouse, CancellationToken ct)
    {
        var exists = await db.FloorStockLists.AnyAsync(l => l.WardId == ward.Id, ct);

        if (exists)
            return;

        db.FloorStockLists.Add(FloorStockList.Create(ward.Id, satellite.Id, warehouse.Id));
        await db.SaveChangesAsync(ct);
    }

    // ---- The crash trolley -------------------------------------------------------------------------

    private static async Task KitAsync(ApplicationDbContext db, PharmacyLocation pharmacy, Ward ward, CancellationToken ct)
    {
        var template = await db.MedicationKitTemplates.FirstOrDefaultAsync(t => t.Code == KitTemplateCode, ct);

        if (template is null)
        {
            template = MedicationKitTemplate.Create(
                KitTemplateCode, "Demo Crash Trolley", pharmacy.Id, nameAr: "عربة الطوارئ التجريبية");
            db.MedicationKitTemplates.Add(template);
            await db.SaveChangesAsync(ct);
        }

        var exists = await db.MedicationKits.AnyAsync(k => k.Code == KitCode, ct);

        if (exists)
            return;

        db.MedicationKits.Add(MedicationKit.Create(template.Id, KitCode, pharmacy.Id, ward.Id));
        await db.SaveChangesAsync(ct);
    }

    // ---- A queue caught mid-shift ------------------------------------------------------------------

    private static async Task<AppUser?> PrescriberAsync(ApplicationDbContext db, CancellationToken ct) =>
        await db.AppUsers.FirstOrDefaultAsync(ct);

    private static async Task QueueAsync(
        ApplicationDbContext db, IReadOnlyList<DemoProduct> products, AppUser? prescriber, CancellationToken ct)
    {
        if (products.Count == 0 || prescriber is null)
            return;

        // Keyed on the national id: Mrn is generated by the entity itself and cannot be supplied,
        // so it is no use as an idempotency key.
        var patients = new (string NationalId, string First, string Last, BiologicalSex Sex)[]
        {
            ("DEMO-0001", "Layla", "Haddad", BiologicalSex.Female),
            ("DEMO-0002", "Omar", "Nasser", BiologicalSex.Male),
            ("DEMO-0003", "Sami", "Khoury", BiologicalSex.Male),
        };

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        for (var i = 0; i < patients.Length; i++)
        {
            var (nationalId, first, last, sex) = patients[i];

            var patient = await db.Patients.FirstOrDefaultAsync(p => p.NationalId == nationalId, ct);

            if (patient is null)
            {
                patient = Patient.Create(
                    PersonName.Create(first, last), new DateOnly(1975 + i * 6, 3, 14), sex, nationalId: nationalId);
                db.Patients.Add(patient);
                await db.SaveChangesAsync(ct);
            }

            var encounter = await db.Encounters.FirstOrDefaultAsync(e => e.PatientId == patient.Id, ct);

            if (encounter is null)
            {
                encounter = Encounter.Create(
                    patient.Id, EncounterType.Inpatient, "Demonstration admission", "Demo Facility",
                    now.AddDays(-1), providerId: prescriber.Id);
                db.Encounters.Add(encounter);
                await db.SaveChangesAsync(ct);
            }

            var product = products[i % products.Count];
            var display = product.Concept.GenericNameEn;

            var alreadyQueued = await db.PharmacyOrders.AnyAsync(
                o => o.PatientId == patient.Id && o.MedicationConceptId == product.Concept.Id, ct);

            if (alreadyQueued)
                continue;

            var medicationOrder = MedicationOrder.Create(
                patient.Id, encounter.Id, display, "500 mg", MedicationRoute.Oral, "TDS",
                today, prescriber.Id, MedicationSource.Inpatient);
            db.MedicationOrders.Add(medicationOrder);
            await db.SaveChangesAsync(ct);

            // Saving the MedicationOrder above can already have produced the PharmacyOrder:
            // PharmacyOrderIntake picks inpatient orders up on its own, and PharmacyOrders has a
            // unique index on MedicationOrderId. Adding a second one threw
            // IX_PharmacyOrders_MedicationOrderId and took the whole Development startup with it,
            // so a clean database could not be brought up at all.
            var order = await db.PharmacyOrders
                .FirstOrDefaultAsync(o => o.MedicationOrderId == medicationOrder.Id, ct);

            if (order is null)
            {
                order = PharmacyOrder.Create(
                    medicationOrder.Id, patient.Id, encounter.Id, display, MedicationRoute.Oral,
                    today, now.AddHours(-(i + 1)), product.Concept.Id, requestedQuantity: 3m);
                db.PharmacyOrders.Add(order);
            }

            // Three orders at three stages, so the board shows a pipeline rather than one column.
            if (i == 1)
                order.MarkAwaitingClarification(now.AddMinutes(-30));

            if (i == 2)
                order.MarkReadyForPreparation(now.AddMinutes(-15));

            await db.SaveChangesAsync(ct);
        }
    }

    // ---- The controlled register, and a question waiting on somebody --------------------------------

    private static async Task ControlledActivityAsync(
        ApplicationDbContext db, PharmacyLocation pharmacy, IReadOnlyList<DemoProduct> products,
        AppUser? prescriber, CancellationToken ct)
    {
        var controlled = products.FirstOrDefault(p => p.Concept.IsControlled);

        if (controlled is null || prescriber is null)
            return;

        var exists = await db.ControlledDrugRegisterEntries.AnyAsync(
            e => e.MedicationProductId == controlled.Product.Id, ct);

        if (exists)
            return;

        var now = DateTimeOffset.UtcNow;

        db.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
            pharmacy.Id, controlled.Concept.Id, controlled.Product.Id,
            ControlledRegisterEntryType.Receipt, 20m, now.AddHours(-6), prescriber.Id));

        db.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
            pharmacy.Id, controlled.Concept.Id, controlled.Product.Id,
            ControlledRegisterEntryType.IssueToPatient, 2m, now.AddHours(-2), prescriber.Id));

        await db.SaveChangesAsync(ct);
    }

    // ---- A recall being worked ----------------------------------------------------------------------

    private static async Task RecallAsync(ApplicationDbContext db, IReadOnlyList<DemoItem> items, CancellationToken ct)
    {
        var recalled = items.FirstOrDefault();

        if (recalled is null)
            return;

        var exists = await db.ProductRecalls.AnyAsync(r => r.ItemId == recalled.Item.Id, ct);

        if (exists)
            return;

        db.ProductRecalls.Add(ProductRecall.Create(
            _ => "RCL-DEMO-0001",
            recalled.Item.Id,
            RecallSource.Manufacturer,
            RecallClassification.ClassII,
            "Demonstration recall: particulate matter reported in one lot.",
            DateTimeOffset.UtcNow.AddDays(-2)));

        await db.SaveChangesAsync(ct);
    }
}
