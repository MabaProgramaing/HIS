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
    /// <summary>
    /// The Inventory item codes this seeder stocks its shelf from, and the ones its medication
    /// products are dispensed as. Both are expected to name rows <see cref="InventorySeeder"/>
    /// defines, and to name the same rows as each other -- a product with no stock cannot be
    /// dispensed, and stock with no product cannot be found. Tests hold both to that.
    /// </summary>
    public static IReadOnlySet<string> DispensableItemCodes => Dispensable.Select(row => row.ItemCode).ToHashSet();

    /// <inheritdoc cref="DispensableItemCodes"/>
    public static IReadOnlySet<string> MedicineItemCodes => Medicines.Select(row => row.ItemCode).ToHashSet();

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
        await FloorStockAsync(dbContext, ward, satellite, warehouse, products, cancellationToken);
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

    /// <summary>
    /// What the demonstration pharmacy dispenses, named by the <b>Inventory</b> item code it is
    /// stocked as (item code, English name, Arabic name, lot, days until expiry).
    ///
    /// <para>
    /// These are <see cref="InventorySeeder"/>'s own catalogue rows, not pharmacy inventions. It
    /// used to be the other way round -- this seeder created four <c>DEMO-*</c> items of its own,
    /// which gave the hospital two parallel catalogues: a second Amoxicillin, a second Paracetamol
    /// and, worse, a second Morphine, so the controlled register and the inventory ledger were
    /// describing different stock under the same name. <see cref="MedicationProduct"/> calls
    /// <c>InventoryItemId</c> "the single link to the enterprise Inventory" and refuses to exist
    /// without one, which is the whole point: a dispensed product and the stock it came off have to
    /// be the same row, or availability, valuation and expiry each answer a different question.
    /// </para>
    ///
    /// <para>The lot numbers and expiries are invented -- that part is demonstration activity.</para>
    /// </summary>
    private static readonly (string ItemCode, string Name, string ArabicName, string Lot, int ExpiryInDays)[] Dispensable =
    [
        ("ITM-AMOX250", "Amoxicillin 250mg Capsule", "أموكسيسيلين 250 ملغ كبسولة", "AMX-2601", 300),
        ("ITM-PARA500", "Paracetamol 500mg Tablet", "باراسيتامول 500 ملغ قرص", "PAR-2602", 200),
        ("ITM-MORPH", "Morphine Sulfate 10mg/mL Ampoule", "مورفين سلفات 10 ملغ/مل أمبولة", "MOR-2603", 400),
        // Deliberately inside the near-expiry window, so that worklist opens with something on it.
        ("ITM-VANCO", "Vancomycin 1g Vial", "فانكومايسين 1 غ قارورة", "VAN-2604", 45),
        ("ITM-CEFTRI", "Ceftriaxone 1g Vial", "سيفترياكسون 1 غ قارورة", "CFT-2605", 260),
        ("ITM-INSUL", "Insulin Glargine 100IU/mL", "إنسولين جلارجين 100 وحدة/مل", "INS-2606", 150),
        ("ITM-FENT", "Fentanyl 100mcg/2mL Ampoule", "فنتانيل 100 ميكروغرام/2 مل أمبولة", "FEN-2607", 365),
        ("ITM-KCL", "Potassium Chloride 10% 10mL Ampoule", "كلوريد البوتاسيوم 10% 10 مل أمبولة", "KCL-2608", 420),
    ];

    /// <summary>
    /// The medication concept and product for each dispensable item, keyed by that item's code so a
    /// row added to one table cannot silently pair with the wrong row in the other.
    ///
    /// <para>
    /// Brand names are invented on purpose -- a real trademark has no business in seed data -- while
    /// the generic name, the controlled flag and the high-alert flag are the real clinical facts the
    /// screens are meant to react to.
    /// </para>
    /// </summary>
    private static readonly (
        string ItemCode, string Code, string Generic, string Brand, bool Controlled, bool HighAlert,
        string Dose, MedicationRoute Route, string Frequency)[] Medicines =
    [
        ("ITM-AMOX250", "DEMO-AMOX-250", "Amoxicillin", "Demoxil", false, false, "500 mg", MedicationRoute.Oral, "TDS"),
        ("ITM-PARA500", "DEMO-PARA-500", "Paracetamol", "Demofen", false, false, "1 g", MedicationRoute.Oral, "QDS PRN"),
        ("ITM-MORPH", "DEMO-MORPH-10", "Morphine", "Demorphine", true, true, "5 mg", MedicationRoute.IV, "Q4H PRN"),
        ("ITM-VANCO", "DEMO-VANC-1G", "Vancomycin", "Demomycin", false, true, "1 g", MedicationRoute.IV, "BD"),
        ("ITM-CEFTRI", "DEMO-CEFTRI-1G", "Ceftriaxone", "Democeph", false, false, "1 g", MedicationRoute.IV, "OD"),
        ("ITM-INSUL", "DEMO-INSUL-GLAR", "Insulin Glargine", "Demoglar", false, true, "18 units", MedicationRoute.Subcutaneous, "Nocte"),
        ("ITM-FENT", "DEMO-FENT-100", "Fentanyl", "Demofent", true, true, "50 mcg", MedicationRoute.IV, "Q2H PRN"),
        ("ITM-KCL", "DEMO-KCL-10", "Potassium Chloride", "Demokal", false, true, "20 mmol", MedicationRoute.IV, "Once"),
    ];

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

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = new List<DemoItem>();

        foreach (var (code, name, arabicName, lot, expiryInDays) in Dispensable)
        {
            var item = await db.Items.FirstOrDefaultAsync(i => i.Code == code, ct);

            if (item is null)
            {
                // InventorySeeder has already run in the application and owns these rows; this
                // creates them only where it has not, which in practice means a test fixture that
                // cannot run it. Same code, same name, same Arabic name, so the two paths converge
                // on one catalogue row rather than two -- and a test asserts every code here is one
                // InventorySeeder defines, which is what keeps the names from drifting apart.
                item = Item.Create(
                    code, name, category.Id, unit.Id, arabicName: arabicName,
                    lotTrackingRequired: true, expiryTrackingRequired: true, type: ItemType.Drug);
                db.Items.Add(item);
                await db.SaveChangesAsync(ct);
            }

            result.Add(new DemoItem(item, lot, today.AddDays(expiryInDays)));
        }

        return result;
    }

    /// <summary>A seeded medicine, with how it is actually prescribed -- the queue writes real orders from this.</summary>
    private sealed record DemoProduct(
        string ItemCode, MedicationConcept Concept, MedicationProduct Product,
        string Dose, MedicationRoute Route, string Frequency);

    private static async Task<IReadOnlyList<DemoProduct>> MedicationsAsync(
        ApplicationDbContext db, Catalog catalog, IReadOnlyList<DemoItem> items, CancellationToken ct)
    {
        if (items.Count == 0)
            return [];

        var itemsByCode = items.ToDictionary(demo => demo.Item.Code, demo => demo.Item);
        var result = new List<DemoProduct>();

        foreach (var (itemCode, code, generic, brand, controlled, highAlert, dose, route, frequency) in Medicines)
        {
            // Paired by item code rather than by position: the two tables used to be walked with
            // one index, so inserting a row into one of them would have quietly given a product
            // somebody else's stock.
            if (!itemsByCode.TryGetValue(itemCode, out var stockItem))
                continue;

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
                product = MedicationProduct.Create(concept.Id, productCode, brand, stockItem.Id, 1m);
                db.MedicationProducts.Add(product);
                await db.SaveChangesAsync(ct);
            }

            result.Add(new DemoProduct(itemCode, concept, product, dose, route, frequency));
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

    /// <summary>
    /// The ward's floor-stock list, and what is on it.
    ///
    /// <para>
    /// The list used to be created empty, which is the same empty board this seeder exists to
    /// prevent -- a ward stock list with no lines renders a header and nothing else. Each line ties
    /// the ward's par level to both halves of the relation at once: <c>AddLine</c> takes the
    /// medication product and the inventory item it is stocked as, which is the join the
    /// replenishment run and the ward count both read.
    /// </para>
    ///
    /// <para>
    /// A controlled drug on a ward requires a second pair of eyes to count, so `requiresWitness`
    /// follows the concept rather than being set by hand.
    /// </para>
    /// </summary>
    private static async Task FloorStockAsync(
        ApplicationDbContext db, Ward ward, PharmacyLocation satellite, Warehouse warehouse,
        IReadOnlyList<DemoProduct> products, CancellationToken ct)
    {
        // (par, max) per medicine, by the item it is stocked as. Everything a ward would keep at
        // the bedside; the rest stays in the pharmacy.
        var parLevels = new Dictionary<string, (decimal Par, decimal Max)>
        {
            ["ITM-PARA500"] = (40m, 80m),
            ["ITM-AMOX250"] = (20m, 40m),
            ["ITM-MORPH"] = (4m, 8m),
            ["ITM-FENT"] = (2m, 6m),
            ["ITM-CEFTRI"] = (6m, 12m),
            ["ITM-KCL"] = (4m, 10m),
        };

        var list = await db.FloorStockLists
            .Include(l => l.Lines)
            .FirstOrDefaultAsync(l => l.WardId == ward.Id, ct);

        var changed = false;

        if (list is null)
        {
            list = FloorStockList.Create(ward.Id, satellite.Id, warehouse.Id);
            db.FloorStockLists.Add(list);
            changed = true;
        }

        foreach (var product in products)
        {
            // Keyed on the inventory item, because a par level is a statement about the thing on
            // the shelf rather than about the brand printed on it.
            if (!parLevels.TryGetValue(product.ItemCode, out var level))
                continue;

            // AddLine refuses a product already on the list, so a re-run must skip rather than ask.
            if (list.Lines.Any(line => line.MedicationProductId == product.Product.Id && line.IsActive))
                continue;

            // A list left by an earlier run is already tracked, so a line handed to it would be
            // inferred Modified rather than Added (HIS-104).
            db.FloorStockListLines.Add(list.AddLine(
                product.Product.Id,
                product.Product.InventoryItemId,
                level.Par,
                level.Max,
                requiresWitness: product.Concept.IsControlled));

            changed = true;
        }

        if (changed)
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

        // One patient per seeded medicine, so the queue opens looking like a shift in progress
        // rather than three orders, and so every product is exercised by something.
        //
        // Keyed on the national id: Mrn is generated by the entity itself and cannot be supplied,
        // so it is no use as an idempotency key.
        var patients = new (string NationalId, string First, string Last, BiologicalSex Sex)[]
        {
            ("DEMO-0001", "Layla", "Haddad", BiologicalSex.Female),
            ("DEMO-0002", "Omar", "Nasser", BiologicalSex.Male),
            ("DEMO-0003", "Sami", "Khoury", BiologicalSex.Male),
            ("DEMO-0004", "Rania", "Darwish", BiologicalSex.Female),
            ("DEMO-0005", "Yusuf", "Mansour", BiologicalSex.Male),
            ("DEMO-0006", "Hala", "Sabbagh", BiologicalSex.Female),
            ("DEMO-0007", "Karim", "Fakhoury", BiologicalSex.Male),
            ("DEMO-0008", "Nour", "Barakat", BiologicalSex.Female),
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

            // Guarded on the MedicationOrder this seeder writes itself, not on the PharmacyOrder.
            //
            // The PharmacyOrder is usually not this seeder's work at all: saving the medication
            // order below makes PharmacyOrderIntake pick it up, and intake leaves
            // MedicationConceptId null because it has only a free-text medicine name to go on. So
            // a guard looking for (patient, concept) matched nothing however many times it had run,
            // and every Development boot added another order per demo patient -- the doubling this
            // seeder's own doc comment promises not to do. Patients and encounters were unaffected,
            // which is why it looked fine.
            var alreadyOrdered = await db.MedicationOrders.AnyAsync(
                o => o.PatientId == patient.Id && o.MedicationName == display, ct);

            if (alreadyOrdered)
                continue;

            // The medicine's own dose and route, not one dose for everything: "Fentanyl 500 mg
            // Oral" is not an order anybody could verify, and a demonstration queue full of them
            // teaches the wrong thing about the screen.
            var medicationOrder = MedicationOrder.Create(
                patient.Id, encounter.Id, display, product.Dose, product.Route, product.Frequency,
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
        if (prescriber is null)
            return;

        var now = DateTimeOffset.UtcNow;
        var wrote = false;

        // Every controlled medicine, not just the first one found. A register holding one drug
        // cannot show what the register is for: the running balance per medicine, and the fact that
        // two of them are counted separately.
        foreach (var controlled in products.Where(p => p.Concept.IsControlled))
        {
            var exists = await db.ControlledDrugRegisterEntries.AnyAsync(
                e => e.MedicationProductId == controlled.Product.Id, ct);

            if (exists)
                continue;

            db.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacy.Id, controlled.Concept.Id, controlled.Product.Id,
                ControlledRegisterEntryType.Receipt, 20m, now.AddHours(-6), prescriber.Id));

            db.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                pharmacy.Id, controlled.Concept.Id, controlled.Product.Id,
                ControlledRegisterEntryType.IssueToPatient, 2m, now.AddHours(-2), prescriber.Id));

            wrote = true;
        }

        if (wrote)
            await db.SaveChangesAsync(ct);
    }

    // ---- A recall being worked ----------------------------------------------------------------------

    private static async Task RecallAsync(ApplicationDbContext db, IReadOnlyList<DemoItem> items, CancellationToken ct)
    {
        var recalled = items.FirstOrDefault();

        if (recalled is null)
            return;

        // Keyed on the number, which is what the unique index holds: which item comes first is not
        // stable across runs, so an item-keyed check let a re-run collide with its own earlier row.
        const string number = "RCL-DEMO-0001";

        var exists = await db.ProductRecalls.IgnoreQueryFilters().AnyAsync(r => r.Number == number, ct);

        if (exists)
            return;

        db.ProductRecalls.Add(ProductRecall.Create(
            _ => number,
            recalled.Item.Id,
            RecallSource.Manufacturer,
            RecallClassification.ClassII,
            "Demonstration recall: particulate matter reported in one lot.",
            DateTimeOffset.UtcNow.AddDays(-2)));

        await db.SaveChangesAsync(ct);
    }
}
