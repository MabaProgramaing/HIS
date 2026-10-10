using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Replenishment;
using GreenLand.Application.Features.Inventory.SupplierContracts;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Development-only demo data for the inventory module: a realistic small-hospital catalog
/// (units, categories, tags, ~20 items), a warehouse structure with departmental stores, a few
/// suppliers, and opening-balance ledger entries so the dashboard/valuation/shortage/expiry
/// screens render real numbers instead of an empty environment. Unlike IdentitySeeder and
/// AnatomicalStructureSeeder this is NOT reference data, so Program.cs guards it behind
/// IsDevelopment().
///
/// Idempotent by natural key (code / name): each block skips entities that already exist, so it
/// is safe to re-run on every dev boot and safe to extend by appending rows. Every named entity
/// carries an ArabicName so the Arabic-language UI has something real to show.
/// </summary>
public static class InventorySeeder
{
    private static readonly (string Code, string Name, string ArabicName)[] Units =
    [
        ("EA", "Each", "حبة"),
        ("BOX", "Box", "علبة"),
        ("PACK", "Pack", "عبوة"),
        ("VIAL", "Vial", "قارورة"),
        ("AMP", "Ampoule", "أمبولة"),
        ("BAG", "Bag", "كيس"),
        ("BTL", "Bottle", "زجاجة"),
        ("ROLL", "Roll", "لفة"),
    ];

    private static readonly (string Code, string Name, string ArabicName)[] Categories =
    [
        ("MED", "Medications", "أدوية"),
        ("CONS", "Medical Consumables", "مستهلكات طبية"),
        ("SURG", "Surgical Supplies", "مستلزمات جراحية"),
        ("PPE", "Personal Protective Equipment", "معدات الوقاية الشخصية"),
        ("LAB", "Laboratory Reagents", "كواشف مخبرية"),
        ("CLEAN", "Cleaning & Disinfection", "التنظيف والتطهير"),
        ("EQUIP", "Medical Equipment", "معدات طبية"),
    ];

    private static readonly (string Name, string ArabicName)[] Tags =
    [
        ("Cold Chain", "سلسلة التبريد"),
        ("High Value", "عالي القيمة"),
        ("Controlled Substance", "مادة خاضعة للرقابة"),
        ("Fast Moving", "سريع الحركة"),
        ("Sterile", "معقم"),
    ];

    private static readonly (string Code, string Name, string ArabicName)[] Warehouses =
    [
        ("MAIN", "Main Central Store", "المخزن المركزي الرئيسي"),
        ("PHARM", "Pharmacy Store", "مخزن الصيدلية"),
        ("COLD", "Cold Storage", "التخزين المبرد"),
        ("ER", "Emergency Department Store", "مخزن قسم الطوارئ"),
        ("OR", "Operating Theatre Store", "مخزن غرفة العمليات"),
        ("ICU", "Intensive Care Unit Store", "مخزن العناية المركزة"),
    ];

    private static readonly (string Code, string Name, string ArabicName)[] Suppliers =
    [
        ("SUP-GULF", "Gulf Medical Supplies Co.", "شركة الخليج للمستلزمات الطبية"),
        ("SUP-PHARMA", "United Pharmaceuticals", "الاتحاد للأدوية"),
        ("SUP-LABTEC", "LabTech Diagnostics", "لابتك للتشخيص"),
        ("SUP-SAFECARE", "SafeCare Distribution", "سيف كير للتوزيع"),
    ];

    /// <summary>
    /// (item code, English name, Arabic name, category code, base unit code, min qty, units per
    /// carton, lot tracked, expiry tracked, opening balance in the main store, tag names).
    /// </summary>
    private static readonly (
        string Code, string Name, string ArabicName, string CategoryCode, string UnitCode,
        decimal MinQty, decimal? UnitsPerCarton, bool Lot, bool Expiry, decimal OpeningBalance,
        ItemType Type, string[] Tags)[] Items =
    [
        // ---- Medicines ---------------------------------------------------------------------------
        // The ones a pharmacy dispenses are typed Drug so that PharmacyDemoSeeder can take its
        // dispensable products from this catalogue instead of inventing a parallel one. Every code
        // PharmacyDemoSeeder asks for is here, and a test asserts that stays true.
        ("ITM-PARA500", "Paracetamol 500mg Tablet", "باراسيتامول 500 ملغ قرص", "MED", "EA", 2000m, 1000m, true, true, 5000m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-AMOX250", "Amoxicillin 250mg Capsule", "أموكسيسيلين 250 ملغ كبسولة", "MED", "EA", 1000m, 500m, true, true, 2400m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-INSUL", "Insulin Glargine 100IU/mL", "إنسولين جلارجين 100 وحدة/مل", "MED", "VIAL", 50m, 10m, true, true, 120m, ItemType.Drug, ["Cold Chain", "High Value"]),
        ("ITM-MORPH", "Morphine Sulfate 10mg/mL Ampoule", "مورفين سلفات 10 ملغ/مل أمبولة", "MED", "AMP", 40m, 10m, true, true, 60m, ItemType.Drug, ["Controlled Substance", "High Value"]),
        ("ITM-ADREN", "Adrenaline 1mg/mL Ampoule", "أدرينالين 1 ملغ/مل أمبولة", "MED", "AMP", 60m, 10m, true, true, 150m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-NACL09", "Sodium Chloride 0.9% 500mL IV Bag", "كلوريد الصوديوم 0.9% 500 مل كيس وريدي", "MED", "BAG", 300m, 20m, true, true, 800m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-VANCO", "Vancomycin 1g Vial", "فانكومايسين 1 غ قارورة", "MED", "VIAL", 40m, 10m, true, true, 90m, ItemType.Drug, ["High Value"]),
        ("ITM-CEFTRI", "Ceftriaxone 1g Vial", "سيفترياكسون 1 غ قارورة", "MED", "VIAL", 120m, 10m, true, true, 420m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-METRO", "Metronidazole 500mg/100mL Infusion", "ميترونيدازول 500 ملغ/100 مل وريدي", "MED", "BAG", 100m, 20m, true, true, 260m, ItemType.Drug, []),
        ("ITM-OMEP", "Omeprazole 40mg Vial", "أوميبرازول 40 ملغ قارورة", "MED", "VIAL", 80m, 10m, true, true, 230m, ItemType.Drug, []),
        ("ITM-FURO", "Furosemide 20mg/2mL Ampoule", "فوروسيميد 20 ملغ/2 مل أمبولة", "MED", "AMP", 100m, 10m, true, true, 310m, ItemType.Drug, []),
        ("ITM-HEPARIN", "Heparin 5000IU/mL Vial", "هيبارين 5000 وحدة/مل قارورة", "MED", "VIAL", 40m, 10m, true, true, 75m, ItemType.Drug, ["High Value"]),
        ("ITM-KCL", "Potassium Chloride 10% 10mL Ampoule", "كلوريد البوتاسيوم 10% 10 مل أمبولة", "MED", "AMP", 60m, 10m, true, true, 140m, ItemType.Drug, ["High Value"]),
        ("ITM-FENT", "Fentanyl 100mcg/2mL Ampoule", "فنتانيل 100 ميكروغرام/2 مل أمبولة", "MED", "AMP", 30m, 5m, true, true, 48m, ItemType.Drug, ["Controlled Substance", "High Value"]),
        ("ITM-DIAZ", "Diazepam 10mg/2mL Ampoule", "ديازيبام 10 ملغ/2 مل أمبولة", "MED", "AMP", 30m, 5m, true, true, 55m, ItemType.Drug, ["Controlled Substance"]),
        ("ITM-DEXTR5", "Dextrose 5% 500mL IV Bag", "دكستروز 5% 500 مل كيس وريدي", "MED", "BAG", 250m, 20m, true, true, 640m, ItemType.Drug, ["Fast Moving"]),
        ("ITM-SALBUT", "Salbutamol 5mg/mL Nebuliser Solution", "سالبوتامول 5 ملغ/مل محلول استنشاق", "MED", "BTL", 60m, 12m, true, true, 185m, ItemType.Drug, []),

        // ---- Consumables and PPE -----------------------------------------------------------------
        ("ITM-GLOVE-M", "Nitrile Examination Gloves (Medium)", "قفازات فحص نيتريل (وسط)", "PPE", "BOX", 100m, 10m, false, false, 350m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-GLOVE-L", "Nitrile Examination Gloves (Large)", "قفازات فحص نيتريل (كبير)", "PPE", "BOX", 100m, 10m, false, false, 90m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-MASK-N95", "N95 Respirator Mask", "كمامة تنفس N95", "PPE", "BOX", 80m, 20m, false, false, 40m, ItemType.Consumable, []),
        ("ITM-MASK-SURG", "Surgical Face Mask 3-Ply", "كمامة جراحية ثلاثية الطبقات", "PPE", "BOX", 150m, 50m, false, false, 600m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-GOWN", "Disposable Isolation Gown", "عباءة عزل تستخدم لمرة واحدة", "PPE", "PACK", 60m, 10m, false, false, 45m, ItemType.Consumable, []),
        ("ITM-SYR-5ML", "Disposable Syringe 5mL", "حقنة تستخدم لمرة واحدة 5 مل", "CONS", "BOX", 120m, 100m, false, true, 500m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-SYR-10ML", "Disposable Syringe 10mL", "حقنة تستخدم لمرة واحدة 10 مل", "CONS", "BOX", 120m, 100m, false, true, 320m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-IVCANN-20", "IV Cannula 20G", "قنية وريدية 20G", "CONS", "BOX", 80m, 50m, false, true, 200m, ItemType.Consumable, []),
        ("ITM-INFSET", "IV Infusion Set", "طقم إعطاء وريدي", "CONS", "BOX", 100m, 50m, false, true, 340m, ItemType.Consumable, ["Fast Moving"]),
        ("ITM-ECG-ELEC", "ECG Electrodes (Adult)", "أقطاب تخطيط القلب (بالغين)", "CONS", "PACK", 90m, 30m, false, true, 215m, ItemType.Consumable, []),
        ("ITM-CATH-FOL", "Foley Catheter 16Fr", "قسطرة فولي 16", "CONS", "BOX", 50m, 10m, false, true, 130m, ItemType.Consumable, ["Sterile"]),
        ("ITM-GAUZE", "Sterile Gauze Swab 10x10cm", "شاش معقم 10×10 سم", "CONS", "PACK", 200m, 25m, false, true, 900m, ItemType.Consumable, ["Sterile"]),
        ("ITM-BANDAGE", "Crepe Bandage 10cm", "ضمادة كريب 10 سم", "CONS", "ROLL", 150m, 12m, false, false, 400m, ItemType.Consumable, []),
        ("ITM-SUTURE-30", "Absorbable Suture 3-0", "خيط جراحي قابل للامتصاص 3-0", "SURG", "BOX", 40m, 36m, true, true, 75m, ItemType.Consumable, ["Sterile", "High Value"]),
        ("ITM-SCALPEL", "Sterile Scalpel Blade No.15", "شفرة مشرط معقمة رقم 15", "SURG", "BOX", 30m, 100m, false, true, 25m, ItemType.Consumable, ["Sterile"]),

        // An implant is serial- and UDI-bearing by nature: it is the one consumable whose individual
        // identity has to survive into the patient's record.
        ("ITM-ORTHO-PLATE", "Titanium Bone Plate 6-Hole", "صفيحة عظمية تيتانيوم 6 فتحات", "SURG", "EA", 12m, 1m, true, true, 28m, ItemType.Implant, ["Sterile", "High Value"]),

        // ---- Laboratory --------------------------------------------------------------------------
        ("ITM-CBC-REA", "CBC Hematology Reagent Kit", "طقم كاشف أمراض الدم CBC", "LAB", "BTL", 15m, 4m, true, true, 30m, ItemType.Reagent, ["Cold Chain", "High Value"]),
        ("ITM-GLUCOSE", "Blood Glucose Test Strips", "شرائط فحص سكر الدم", "LAB", "BOX", 50m, 25m, true, true, 18m, ItemType.Reagent, ["Fast Moving"]),

        // ---- Cleaning ----------------------------------------------------------------------------
        ("ITM-CHLORHEX", "Chlorhexidine 2% Solution 500mL", "محلول كلورهيكسيدين 2% 500 مل", "CLEAN", "BTL", 60m, 12m, true, true, 140m, ItemType.Consumable, []),
        ("ITM-ALCOHOL", "Isopropyl Alcohol 70% 1L", "كحول أيزوبروبيل 70% 1 لتر", "CLEAN", "BTL", 40m, 12m, false, true, 12m, ItemType.Consumable, []),

        // ---- Equipment ---------------------------------------------------------------------------
        // Typed DeviceAsset, which is what the equipment register accepts: RegisterEquipmentUnit
        // refuses an item that is not a DeviceAsset or a SparePart, so these are the catalogue rows
        // the individually-tracked machines in SeedEquipmentAsync hang off. Not lot or expiry
        // tracked -- a wheelchair has a serial number and a warranty, not a batch and a shelf life.
        ("ITM-INFPUMP", "Volumetric Infusion Pump", "مضخة تسريب حجمية", "EQUIP", "EA", 4m, 1m, false, false, 14m, ItemType.DeviceAsset, ["High Value"]),
        ("ITM-WHEELCH", "Wheelchair (Standard, Folding)", "كرسي متحرك (قياسي، قابل للطي)", "EQUIP", "EA", 6m, 1m, false, false, 22m, ItemType.DeviceAsset, []),
        ("ITM-NUSTEP", "Recumbent Cross Trainer", "جهاز تمارين أفقي", "EQUIP", "EA", 1m, 1m, false, false, 4m, ItemType.DeviceAsset, ["High Value"]),
        ("ITM-CENTRI", "Benchtop Laboratory Centrifuge", "جهاز نبذ مركزي مخبري", "EQUIP", "EA", 1m, 1m, false, false, 3m, ItemType.DeviceAsset, ["High Value"]),
        ("ITM-DEFIB", "Defibrillator with Monitor", "جهاز إنعاش قلبي مع شاشة", "EQUIP", "EA", 2m, 1m, false, false, 6m, ItemType.DeviceAsset, ["High Value"]),
        ("ITM-PUMP-BATT", "Infusion Pump Battery Pack", "حزمة بطارية مضخة التسريب", "EQUIP", "EA", 8m, 1m, false, false, 26m, ItemType.SparePart, []),
    ];

    /// <summary>
    /// Every item code this catalogue defines. Inventory owns the item master, so another seeder
    /// that needs a stock row asks for one of these rather than creating its own -- which is what
    /// <see cref="PharmacyDemoSeeder"/> does for the products it dispenses, and what a test holds
    /// it to.
    /// </summary>
    public static readonly IReadOnlySet<string> ItemCodes = Items.Select(row => row.Code).ToHashSet();

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var unitsByCode = await SeedUnitsAsync(dbContext, cancellationToken);
        var categoriesByCode = await SeedCategoriesAsync(dbContext, cancellationToken);
        var tagsByName = await SeedTagsAsync(dbContext, cancellationToken);
        var warehousesByCode = await SeedWarehousesAsync(dbContext, cancellationToken);
        await SeedSuppliersAsync(dbContext, cancellationToken);
        var itemsByCode = await SeedItemsAsync(dbContext, unitsByCode, categoriesByCode, tagsByName, cancellationToken);

        await SeedOpeningBalancesAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);

        // Before procurement, so the seeded purchase orders are priced against a live contract and
        // the price-variance worklist opens with something real on it (spec §27.3, §43).
        await SeedSupplierItemsAsync(dbContext, itemsByCode, cancellationToken);
        await SeedSupplierContractsAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);

        await SeedProcurementHistoryAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);

        // The seeders above append ledger rows directly rather than going through the command
        // handlers, so nothing has projected them into StockBalances yet. Every seeder below reads
        // balances to pick its subject, and without this they all silently no-op on a fresh database.
        await ProjectSeededBalancesAsync(dbContext, cancellationToken);

        await SeedDistributionHistoryAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);
        await SeedPickingPoliciesAsync(dbContext, cancellationToken);
        await SeedProcedureTemplatesAsync(dbContext, itemsByCode, cancellationToken);

        await ProjectSeededBalancesAsync(dbContext, cancellationToken);

        await SeedReturnsAsync(dbContext, warehousesByCode, cancellationToken);
        await SeedDisposalsAsync(dbContext, warehousesByCode, cancellationToken);
        await SeedRecallAsync(dbContext, warehousesByCode, cancellationToken);
        await SeedConsignmentAsync(dbContext, warehousesByCode, cancellationToken);
        await SeedReplenishmentAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);

        // After par levels and stock balances exist, so the planner has something to plan against.
        await SeedReplenishmentSuggestionsAsync(dbContext, cancellationToken);
        await SeedBlindCountAsync(dbContext, itemsByCode, warehousesByCode, cancellationToken);
        await SeedClassificationsAsync(dbContext, itemsByCode, cancellationToken);
        await SeedBarcodesAndLabelsAsync(dbContext, itemsByCode, cancellationToken);
        await SeedColdChainAsync(dbContext, warehousesByCode, cancellationToken);
        await SeedEquipmentAsync(dbContext, itemsByCode, cancellationToken);
    }

    /// <summary>
    /// (asset tag, item code, serial, supplier code, status, commissioned days ago, warranty in days).
    /// </summary>
    private static readonly (
        string AssetTag, string ItemCode, string Serial, string SupplierCode,
        EquipmentStatus Status, int CommissionedDaysAgo, int WarrantyInDays, string? Notes)[] Equipment =
    [
        // Six identical pumps, six asset tags, six serials -- the whole reason equipment is
        // identified rather than counted. Two of them are off the floor, which is what makes the
        // status filter worth having on screen.
        ("EQ-00001", "ITM-INFPUMP", "NS-IP-44120", "SUP-GULF", EquipmentStatus.InService, 420, 310, null),
        ("EQ-00002", "ITM-INFPUMP", "NS-IP-44121", "SUP-GULF", EquipmentStatus.InService, 420, 310, null),
        ("EQ-00003", "ITM-INFPUMP", "NS-IP-44122", "SUP-GULF", EquipmentStatus.InMaintenance, 420, 310, "Flow accuracy check overdue."),
        ("EQ-00004", "ITM-INFPUMP", "NS-IP-44123", "SUP-GULF", EquipmentStatus.AwaitingRepair, 415, -40, "Door latch broken; out of warranty."),
        ("EQ-00005", "ITM-INFPUMP", "NS-IP-39007", "SUP-GULF", EquipmentStatus.Retired, 2200, -800, "Replaced by the 2025 fleet."),

        ("EQ-00006", "ITM-WHEELCH", "WC-7781", "SUP-SAFECARE", EquipmentStatus.InService, 900, -170, null),
        ("EQ-00007", "ITM-WHEELCH", "WC-7782", "SUP-SAFECARE", EquipmentStatus.InService, 900, -170, null),
        // Equipment genuinely goes missing, and Lost is deliberately not a closed state: the
        // question is still open, unlike a scrapped machine.
        ("EQ-00008", "ITM-WHEELCH", "WC-7783", "SUP-SAFECARE", EquipmentStatus.Lost, 900, -170, "Not found at the last two counts."),

        // Warranty inside the 90-day lookahead, so the expiry sweep and its badge open with
        // something real on them rather than an empty list.
        ("EQ-00009", "ITM-NUSTEP", "NST-2210-A", "SUP-GULF", EquipmentStatus.InService, 240, 55, null),
        ("EQ-00010", "ITM-CENTRI", "CF-5512", "SUP-LABTEC", EquipmentStatus.InService, 160, 70, "Calibration certificate on file."),
        ("EQ-00011", "ITM-DEFIB", "DF-9001", "SUP-GULF", EquipmentStatus.InService, 300, 430, null),
        ("EQ-00012", "ITM-DEFIB", "DF-9002", "SUP-GULF", EquipmentStatus.InService, 300, 430, null),

        // A spare part is tracked the same way once it carries a serial worth following.
        ("EQ-00013", "ITM-PUMP-BATT", "BP-1140", "SUP-GULF", EquipmentStatus.InService, 90, 640, null),
    ];

    /// <summary>
    /// The equipment register: individually identified machines hanging off the DeviceAsset and
    /// SparePart rows in the catalogue, each with the supplier that sold it and a warranty date, in
    /// a spread of statuses so the list, the status filter and the warranty sweep all open with
    /// something on them.
    ///
    /// <para>
    /// Placement is deliberately partial. A unit's department, room and facility are plain Guids
    /// pointing at HR's <c>OrgUnit</c> and the EMR's <c>Room</c>, and nothing seeds either of those
    /// -- so rather than invent a second definition of another module's master data (the mistake
    /// every seeder here is written to avoid), custody is recorded against a real user account and
    /// the department, room and facility are left unanswered. Assigning them is a one-click action
    /// on screen once a hospital has an org tree.
    /// </para>
    ///
    /// <para>
    /// Idempotent on the asset tag, which is globally unique -- the tag is what is physically stuck
    /// to the machine, so it is the right natural key to re-run against.
    /// </para>
    /// </summary>
    private static async Task SeedEquipmentAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        CancellationToken ct)
    {
        var suppliersByCode = await dbContext.Suppliers.AsNoTracking()
            .ToDictionaryAsync(s => s.Code, s => s.Id, ct);

        var existingTags = await dbContext.EquipmentUnits.AsNoTracking()
            .Select(u => u.AssetTag)
            .ToListAsync(ct);

        // Whoever holds the kit on the demo data. One account is enough: the point being shown is
        // that a machine has a custodian at all, not that several people do. A real account keeps
        // the custodian's name renderable on screen; where identity seeding has not run -- a test
        // fixture that calls this seeder on its own -- a synthesised id still produces the custody
        // history, the same fallback the distribution and quality blocks above take.
        var custodianUserId = await dbContext.AppUsers.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct) ?? Guid.CreateVersion7();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTimeOffset.UtcNow;
        var added = new List<EquipmentUnit>();

        foreach (var row in Equipment)
        {
            if (existingTags.Contains(row.AssetTag) || !itemsByCode.TryGetValue(row.ItemCode, out var itemId))
                continue;

            suppliersByCode.TryGetValue(row.SupplierCode, out var supplierId);

            var unit = EquipmentUnit.Create(
                itemId,
                row.AssetTag,
                row.Serial,
                warrantyExpiresOn: today.AddDays(row.WarrantyInDays),
                commissionedOn: today.AddDays(-row.CommissionedDaysAgo),
                supplierId: supplierId == Guid.Empty ? null : supplierId,
                notes: row.Notes);

            // Create starts every unit in service, so anything else is a move the register has to
            // record -- and retiring one stamps its decommission date through the same method the
            // application uses, rather than the seeder writing the date itself.
            if (row.Status != EquipmentStatus.InService)
                unit.ChangeStatus(row.Status, today.AddDays(-7));

            dbContext.EquipmentUnits.Add(unit);
            added.Add(unit);
        }

        if (added.Count == 0)
            return;

        await dbContext.SaveChangesAsync(ct);

        foreach (var unit in added)
        {
            // Only what is actually on the floor is in somebody's hands. A machine awaiting repair,
            // retired or lost has no current custodian, and an assignment row saying otherwise
            // would be the record disagreeing with the shelf.
            if (!unit.IsAvailableForUse)
                continue;

            unit.PlaceAt(null, null, null, custodianUserId);

            dbContext.EquipmentAssignments.Add(EquipmentAssignment.Open(
                unit.Id,
                custodianUserId,
                now.AddDays(-30),
                custodianUserId: custodianUserId,
                reason: "Opening custody record for the demonstration fleet."));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds one kit and one published procedure template that uses it, so the demand calculator has
    /// something real to explode: a template whose lines mix a direct material with a kit line, which
    /// is the case that makes the exploded view worth looking at.
    /// </summary>
    private static async Task SeedProcedureTemplatesAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        CancellationToken ct)
    {
        if (await dbContext.ProcedureTemplates.AnyAsync(ct))
            return;

        var uomsByCode = await dbContext.UnitsOfMeasure.AsNoTracking()
            .Select(u => new { u.Code, u.Id })
            .ToDictionaryAsync(u => u.Code, u => u.Id, ct);

        if (!uomsByCode.TryGetValue("EA", out var eachUomId))
            return;

        // Skip quietly if the item seeder did not create these -- a partial seed is better than a crash.
        if (!itemsByCode.TryGetValue("ITM-GAUZE", out var gauze)
            || !itemsByCode.TryGetValue("ITM-SYR-5ML", out var syringe)
            || !itemsByCode.TryGetValue("ITM-GLOVE-M", out var gloves))
        {
            return;
        }

        var kit = LogicalKit.Create("DRESS-01", "Basic Dressing Pack", "طقم ضماد أساسي");
        kit.AddComponent(gauze, 4m, eachUomId);
        kit.AddComponent(gloves, 2m, eachUomId);

        dbContext.LogicalKits.Add(kit);
        await dbContext.SaveChangesAsync(ct);

        var template = ProcedureTemplate.Create(
            "WOUND-CARE", "Routine Wound Care", "العناية الروتينية بالجروح",
            notes: "Seeded example protocol.");

        var version = template.AddVersion(
            DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-6), "Initial seeded protocol.");

        // A direct material plus a kit line: the mix is what makes the exploded demand view useful.
        version.AddLine(syringe, 1m, eachUomId);
        version.AddLine(gauze, 2m, eachUomId, logicalKitId: kit.Id);

        template.PublishVersion(version.VersionNumber);

        dbContext.ProcedureTemplates.Add(template);
        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Rebuilds StockBalances from the ledger rows the seeders have appended so far, using the same
    /// projection the command handlers use. Idempotent: it recomputes each bucket from the full ledger
    /// rather than applying deltas, so calling it twice is harmless.
    /// </summary>
    private static async Task ProjectSeededBalancesAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        await dbContext.SaveChangesAsync(ct);

        var transactions = await dbContext.InventoryTransactions.AsNoTracking().ToListAsync(ct);
        if (transactions.Count == 0)
            return;

        var totals = new Dictionary<(Guid Item, Guid Warehouse, Guid? Location, Guid? Lot, StockStatus Status), decimal>();

        foreach (var tx in transactions)
        {
            var key = (tx.ItemId, tx.WarehouseId, tx.LocationId, tx.StockLotId, tx.StockStatus);
            totals[key] = totals.GetValueOrDefault(key) + tx.SignedQuantity;
        }

        var existing = await dbContext.StockBalances.ToListAsync(ct);
        var existingByKey = existing.ToDictionary(
            b => (b.ItemId, b.WarehouseId, b.LocationId, b.StockLotId, b.StockStatus));

        foreach (var (key, quantity) in totals)
        {
            if (existingByKey.TryGetValue(key, out var row))
                row.SetQuantity(quantity);
            else
                dbContext.StockBalances.Add(StockBalance.Create(
                    key.Item, key.Warehouse, key.Location, key.Lot, key.Status, quantity));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds a week of readings for the cold-storage locations, including one real overnight failure
    /// that recovered and is waiting to be assessed. A screen showing nothing but in-range readings
    /// would not exercise the thing the feature exists for.
    /// </summary>
    private static async Task SeedColdChainAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.TemperatureReadings.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("COLD", out var coldWarehouseId))
            return;

        var locations = await dbContext.WarehouseLocations
            .Where(l => l.WarehouseId == coldWarehouseId
                        && (l.MinTemperatureCelsius != null || l.MaxTemperatureCelsius != null))
            .ToListAsync(ct);

        if (locations.Count == 0)
        {
            // The cold store has no ranged locations yet, so give it one to monitor.
            var fridge = WarehouseLocation.Create(
                coldWarehouseId, "COLD-F1", "Vaccine Fridge 1", arabicName: "ثلاجة اللقاحات 1",
                minTemperatureCelsius: 2m, maxTemperatureCelsius: 8m);

            dbContext.WarehouseLocations.Add(fridge);
            await dbContext.SaveChangesAsync(ct);
            locations = [fridge];
        }

        var now = DateTimeOffset.UtcNow;

        foreach (var location in locations)
        {
            var min = location.MinTemperatureCelsius ?? 2m;
            var max = location.MaxTemperatureCelsius ?? 8m;
            var midpoint = (min + max) / 2m;

            // Twice-daily readings for a week, drifting gently around the midpoint.
            for (var reading = 13; reading >= 0; reading--)
            {
                var readingAt = now.AddHours(-12 * reading);
                var drift = (reading % 5 - 2) * 0.4m;

                dbContext.TemperatureReadings.Add(TemperatureReading.Create(
                    coldWarehouseId, midpoint + drift, readingAt, TemperatureReadingSource.Sensor,
                    location.Id, min, max, deviceReference: $"SEED-SENSOR-{location.Code}"));
            }
        }

        await dbContext.SaveChangesAsync(ct);

        // One genuine overnight failure on the first location, already recovered and awaiting a
        // stability assessment -- that pending decision is the case the review screen is for.
        var failing = locations[0];
        var failMin = failing.MinTemperatureCelsius ?? 2m;
        var failMax = failing.MaxTemperatureCelsius ?? 8m;
        var failStart = now.AddDays(-2);

        var excursion = TemperatureExcursion.Open(
            id => $"SEED-TEX-{id.ToString()[^8..]}",
            coldWarehouseId, failing.Id, failStart,
            peakTemperatureCelsius: failMax + 4m, failMin, failMax);

        foreach (var (offsetHours, celsius) in new[] { (1, failMax + 2.5m), (2, failMax + 4m), (3, failMax + 3m) })
        {
            var readingAt = failStart.AddHours(offsetHours);

            dbContext.TemperatureReadings.Add(TemperatureReading.Create(
                coldWarehouseId, celsius, readingAt, TemperatureReadingSource.Sensor,
                failing.Id, failMin, failMax, deviceReference: $"SEED-SENSOR-{failing.Code}",
                notes: "Compressor fault reported overnight."));

            excursion.RecordReading(celsius, readingAt);
        }

        excursion.Close(failStart.AddHours(4));
        dbContext.TemperatureExcursions.Add(excursion);

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds scannable codes and the label layouts that print them. Every item gets a unit code so the
    /// scanner screens are usable at all; the two cold-chain items also get a carton code with a real
    /// pack size, which is the case that goes wrong silently when a receipt books 1 instead of 24.
    /// </summary>
    private static async Task SeedBarcodesAndLabelsAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        CancellationToken ct)
    {
        if (!await dbContext.ItemBarcodes.AnyAsync(ct))
        {
            var sequence = 1;

            foreach (var (code, itemId) in itemsByCode.OrderBy(kv => kv.Key))
            {
                // A synthetic but well-formed 13-digit code, so the scanner screens have something
                // that behaves like a real EAN rather than an obviously fake string.
                var unitCode = $"629{sequence:D10}";
                dbContext.ItemBarcodes.Add(ItemBarcode.Create(
                    itemId, unitCode, BarcodeType.Ean13, unitsPerScan: 1m, isPrimary: true,
                    notes: "Seeded unit barcode."));

                if (code is "ITM-INSUL" or "ITM-CBC-REA")
                {
                    dbContext.ItemBarcodes.Add(ItemBarcode.Create(
                        itemId, $"1{unitCode}", BarcodeType.Ean13, unitsPerScan: 24m,
                        notes: "Seeded carton barcode: one scan is 24 units."));
                }

                sequence++;
            }

            await dbContext.SaveChangesAsync(ct);
        }

        if (await dbContext.LabelTemplates.AnyAsync(ct))
            return;

        var stockLabel = LabelTemplate.Create(
            "STK-GS1", "Stock label (GS1)", LabelPurpose.StockLabel, LabelSymbology.Gs1DataMatrix,
            widthMm: 50m, heightMm: 30m, arabicName: "ملصق مخزون (GS1)",
            includeLotNumber: true, includeExpiryDate: true,
            footerText: "GreenLand Hospital");
        stockLabel.MarkDefault();

        var locationLabel = LabelTemplate.Create(
            "LOC-C128", "Location label", LabelPurpose.LocationLabel, LabelSymbology.Code128,
            widthMm: 70m, heightMm: 20m, arabicName: "ملصق موقع",
            includeItemName: false);
        locationLabel.MarkDefault();

        var pickLabel = LabelTemplate.Create(
            "PICK-C128", "Pick label", LabelPurpose.PickLabel, LabelSymbology.Code128,
            widthMm: 60m, heightMm: 40m, arabicName: "ملصق تجهيز",
            includeQuantity: true, footerText: "GreenLand Hospital");
        pickLabel.MarkDefault();

        dbContext.LabelTemplates.AddRange(stockLabel, locationLabel, pickLabel);

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds VED criticality for a handful of items, chosen to show the axis that matters: cheap items
    /// that are nonetheless vital. ABC is left for the analysis to compute -- seeding it by hand would
    /// misrepresent a figure whose whole value is that it came from real consumption.
    /// </summary>
    private static async Task SeedClassificationsAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        CancellationToken ct)
    {
        if (await dbContext.ItemClassifications.AnyAsync(ct))
            return;

        (string Code, VedClass Ved, string Rationale)[] classifications =
        [
            ("ITM-INSUL", VedClass.Vital, "No substitute for an insulin-dependent inpatient; a stockout is immediately dangerous."),
            ("ITM-GLUCOSE", VedClass.Vital, "Hypoglycaemia protocol; needed within minutes and cheap to hold."),
            ("ITM-SCALPEL", VedClass.Essential, "Theatre lists stop without it, but alternatives exist at short notice."),
            ("ITM-CBC-REA", VedClass.Essential, "Routine diagnostics degrade materially without reagent cover."),
            ("ITM-GLOVE-L", VedClass.Essential, "Universal precautions; substitutable by size but not optional."),
            ("ITM-GAUZE", VedClass.Desirable, "Widely substitutable consumable."),
        ];

        var seededAt = DateTimeOffset.UtcNow.AddMonths(-2);

        foreach (var (code, ved, rationale) in classifications)
        {
            if (!itemsByCode.TryGetValue(code, out var itemId))
                continue;

            var classification = ItemClassification.Create(itemId);
            classification.SetVed(ved, null, seededAt, rationale);
            dbContext.ItemClassifications.Add(classification);
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds par levels for both replenishment methods, so the screens show the distinction that
    /// justifies the feature: the pharmacy store keeps different levels from the main store for the
    /// same items, and one ward-style item runs on a two-bin kanban loop with a bin already empty and
    /// waiting for someone to act on it.
    /// </summary>
    private static async Task SeedReplenishmentAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.StockParLevels.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("PHARM", out var pharmacyWarehouseId))
            return;

        // Far lower than the item-level minimums, which are sized for the main store -- that gap is
        // the whole reason per-warehouse levels exist.
        (string Code, decimal ReorderPoint, decimal Par)[] parLevels =
        [
            ("ITM-GLOVE-L", 20m, 80m),
            ("ITM-MASK-N95", 15m, 60m),
            ("ITM-ALCOHOL", 10m, 40m),
        ];

        foreach (var (code, reorderPoint, par) in parLevels)
        {
            if (!itemsByCode.TryGetValue(code, out var itemId))
                continue;

            dbContext.StockParLevels.Add(StockParLevel.Create(
                itemId, pharmacyWarehouseId, reorderPoint, par,
                notes: "Seeded ward-level par; the item minimum is sized for the main store."));
        }

        if (!itemsByCode.TryGetValue("ITM-GAUZE", out var kanbanItemId))
        {
            await dbContext.SaveChangesAsync(ct);
            return;
        }

        var kanbanLevel = StockParLevel.Create(
            kanbanItemId, pharmacyWarehouseId, reorderPoint: 25m, parQuantity: 100m,
            method: ReplenishmentMethod.TwoBinKanban,
            notes: "Two-bin loop: nobody on the ward reads stock reports, so the empty bin is the signal.");

        dbContext.StockParLevels.Add(kanbanLevel);

        var binA = KanbanBin.Create(kanbanLevel.Id, kanbanItemId, pharmacyWarehouseId, "PHARM-B1", 50m);
        var binB = KanbanBin.Create(kanbanLevel.Id, kanbanItemId, pharmacyWarehouseId, "PHARM-B2", 50m);

        // One bin already turned, so the kanban screen opens with something to act on rather than a
        // pair of full bins that say nothing.
        binA.MarkEmpty(DateTimeOffset.UtcNow.AddHours(-6), null);

        dbContext.KanbanBins.AddRange(binA, binB);

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds one vendor-managed agreement holding real stock, plus one consumption already awaiting
    /// settlement. Opening the screens on an agreement with nothing under it would hide the only thing
    /// that makes consignment interesting -- stock on our shelf that we do not yet owe for.
    /// </summary>
    private static async Task SeedConsignmentAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.ConsignmentAgreements.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId))
            return;

        var supplierId = await dbContext.Suppliers.AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);

        if (supplierId is null)
            return;

        // A lot that is genuinely on the shelf, so the held-stock figures are real rather than zero.
        var holding = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == mainWarehouseId
                        && b.StockStatus == StockStatus.Available
                        && b.StockLotId != null
                        && b.QuantityOnHand >= 6)
            .Select(b => new { b.ItemId, StockLotId = b.StockLotId!.Value, b.QuantityOnHand })
            .FirstOrDefaultAsync(ct);

        if (holding is null)
            return;

        var lot = await dbContext.StockLots.FirstOrDefaultAsync(l => l.Id == holding.StockLotId, ct);
        if (lot is null || lot.IsConsigned || lot.IsRecallBlocked)
            return;

        var agreement = ConsignmentAgreement.Create(
            id => $"SEED-CSG-{id.ToString()[^8..]}",
            supplierId.Value,
            mainWarehouseId,
            ConsignmentModel.VendorManagedInventory,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-6)),
            effectiveTo: DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6)),
            externalReference: "SEED-VMI-2026-01",
            settlementDays: 30,
            notes: "Supplier monitors levels and tops up without a purchase order.");

        // Reorder point below what is on the shelf, so the replenishment report is not noisy on a
        // freshly seeded database.
        var line = agreement.AddLine(
            holding.ItemId,
            unitPrice: 18.5m,
            currencyCode: "ILS",
            targetQuantity: holding.QuantityOnHand + 10m,
            reorderPoint: Math.Max(1m, holding.QuantityOnHand - 2m));

        agreement.Activate(DateTimeOffset.UtcNow.AddMonths(-6));
        lot.MarkConsigned(agreement.Id);

        dbContext.ConsignmentAgreements.Add(agreement);
        dbContext.ConsignmentAgreementLines.Add(line);

        // One consumption already settled-pending, so the settlement screen has a row to work with.
        dbContext.ConsignmentConsumptions.Add(ConsignmentConsumption.Create(
            agreement.Id,
            holding.ItemId,
            mainWarehouseId,
            quantity: 2m,
            unitPrice: line.UnitPrice,
            currencyCode: line.CurrencyCode,
            consumedAt: DateTimeOffset.UtcNow.AddDays(-5),
            stockLotId: lot.Id,
            lotNumber: lot.LotNumber));

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds one active Class II recall against a real lot, so the recall screens open with both halves
    /// of the problem visible: stock pulled off the shelf into RecallHold, and — where that lot already
    /// reached a patient — a row in the impact report that no stock movement can undo.
    /// </summary>
    private static async Task SeedRecallAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.ProductRecalls.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId))
            return;

        var holding = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == mainWarehouseId
                        && b.StockStatus == StockStatus.Available
                        && b.StockLotId != null
                        && b.QuantityOnHand >= 5)
            .Select(b => new { b.ItemId, StockLotId = b.StockLotId!.Value, b.LocationId, b.QuantityOnHand })
            .FirstOrDefaultAsync(ct);

        if (holding is null)
            return;

        var lot = await dbContext.StockLots.FirstOrDefaultAsync(l => l.Id == holding.StockLotId, ct);
        if (lot is null)
            return;

        var recall = ProductRecall.Create(
            id => $"SEED-RCL-{id.ToString()[^8..]}",
            holding.ItemId,
            RecallSource.Manufacturer,
            RecallClassification.ClassII,
            "Manufacturer reported a packaging integrity defect affecting this batch.",
            DateTimeOffset.UtcNow.AddDays(-4),
            externalReference: "SEED-MFR-2026-0042",
            noticeText: "Batch withdrawn pending investigation. Quarantine all remaining units and identify recipients.");

        recall.Activate(null, DateTimeOffset.UtcNow.AddDays(-4));
        lot.BlockForRecall();

        var blockOut = InventoryTransaction.Create(
            InventoryTransactionType.RecallBlockOut,
            holding.ItemId, mainWarehouseId, holding.QuantityOnHand,
            locationId: holding.LocationId,
            referenceNumber: recall.Number,
            reasonCode: "RECALL_BLOCK",
            lotNumber: lot.LotNumber,
            stockLotId: lot.Id,
            stockStatus: StockStatus.Available);

        var holdIn = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeIn,
            holding.ItemId, mainWarehouseId, holding.QuantityOnHand,
            locationId: holding.LocationId,
            referenceNumber: recall.Number,
            reasonCode: "RECALL_BLOCK",
            lotNumber: lot.LotNumber,
            stockLotId: lot.Id,
            stockStatus: StockStatus.RecallHold);

        foreach (var transaction in new[] { blockOut, holdIn })
        {
            dbContext.InventoryTransactions.Add(transaction);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, ct);
        }

        var affected = recall.RecordAffectedLot(lot.Id, lot.LotNumber, holding.QuantityOnHand);

        dbContext.ProductRecalls.Add(recall);
        dbContext.ProductRecallLots.Add(affected);

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds two disposals at different points of the approval gate: one awaiting a signature, and one
    /// already destroyed with its certificate on file. Both draw on quarantined stock, which is where
    /// goods bound for destruction actually sit. The disposed one posts its own DisposalOut entry, so
    /// the balance the screens show matches the ledger rather than contradicting it.
    /// </summary>
    private static async Task SeedDisposalsAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.DisposalRequests.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId))
            return;

        // Deliberately not scavenging held stock from the earlier seeders: the inspection seeder's
        // rejected stock is shipped straight back to the supplier, so on a fresh database nothing is
        // sitting in quarantine. An expired batch is quarantined here so the disposal screens have a
        // real subject and the balances back it up.
        var candidate = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == mainWarehouseId
                        && b.StockStatus == StockStatus.Available
                        && b.StockLotId != null
                        && b.QuantityOnHand >= 8)
            .Select(b => new { b.ItemId, StockLotId = b.StockLotId!.Value, b.LocationId })
            .FirstOrDefaultAsync(ct);

        if (candidate is null)
            return;

        var lot = await dbContext.StockLots.AsNoTracking().FirstOrDefaultAsync(l => l.Id == candidate.StockLotId, ct);
        if (lot is null)
            return;

        var uomId = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == candidate.ItemId)
            .Select(i => i.BaseUomId)
            .FirstOrDefaultAsync(ct);

        var now = DateTimeOffset.UtcNow;
        const decimal quarantined = 3m;

        foreach (var (type, status) in new[]
                 {
                     (InventoryTransactionType.QuarantineIn, StockStatus.Available),
                     (InventoryTransactionType.StatusChangeIn, StockStatus.Quarantine),
                 })
        {
            dbContext.InventoryTransactions.Add(InventoryTransaction.Create(
                type, candidate.ItemId, mainWarehouseId, quarantined,
                locationId: candidate.LocationId,
                referenceNumber: "SEED-QTN",
                reasonCode: "EXPIRY_SWEEP",
                lotNumber: lot.LotNumber,
                stockLotId: lot.Id,
                stockStatus: status));
        }

        await ProjectSeededBalancesAsync(dbContext, ct);

        // Awaiting a signature: nothing has left the balance, which is the whole point of the gate.
        var pending = DisposalRequest.Create(
            id => $"SEED-DSP-{id.ToString()[^8..]}",
            candidate.ItemId,
            2m,
            uomId,
            mainWarehouseId,
            DisposalReason.Expired,
            DisposalMethod.PharmaceuticalWaste,
            "Past expiry at the quarterly sweep; quarantined pending destruction.",
            now.AddDays(-2),
            sourceStockStatus: StockStatus.Quarantine,
            stockLotId: lot.Id,
            lotNumber: lot.LotNumber,
            estimatedValue: 180m);
        pending.Submit();
        dbContext.DisposalRequests.Add(pending);

        // And one already destroyed, so the screen shows both sides of the approval gate.
        var completed = DisposalRequest.Create(
            id => $"SEED-DSP-{id.ToString()[^8..]}",
            candidate.ItemId,
            1m,
            uomId,
            mainWarehouseId,
            DisposalReason.Damaged,
            DisposalMethod.Incineration,
            "Outer packaging crushed; contents could not be verified.",
            now.AddDays(-9),
            sourceStockStatus: StockStatus.Quarantine,
            stockLotId: lot.Id,
            lotNumber: lot.LotNumber,
            estimatedValue: 65m);
        completed.Submit();
        completed.Approve(null, now.AddDays(-8));

        var writeOff = InventoryTransaction.Create(
            InventoryTransactionType.DisposalOut,
            candidate.ItemId,
            mainWarehouseId,
            completed.Quantity,
            locationId: candidate.LocationId,
            referenceNumber: completed.Number,
            reasonCode: "DISPOSAL_DAMAGED",
            lotNumber: lot.LotNumber,
            stockLotId: lot.Id,
            stockStatus: StockStatus.Quarantine);

        dbContext.InventoryTransactions.Add(writeOff);

        // A different identity signs as witness: a single-signed destruction is not evidence.
        completed.MarkDisposed(writeOff.Id, now.AddDays(-7), null, Guid.CreateVersion7(), "SEED-COD-2026-0007");
        dbContext.DisposalRequests.Add(completed);

        await ProjectSeededBalancesAsync(dbContext, ct);
    }

    /// <summary>
    /// Seeds two returns that sit either side of the disposition rule: sealed stock a ward never
    /// opened, which may go straight back to available, and a damaged pack that may not. Both are left
    /// as drafts so the screen opens with something to decide on rather than a finished history.
    /// </summary>
    private static async Task SeedReturnsAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.ReturnTransactions.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId))
            return;

        var stocked = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == mainWarehouseId && b.StockStatus == StockStatus.Available && b.QuantityOnHand >= 5)
            .Select(b => new { b.ItemId, b.StockLotId })
            .Take(2)
            .ToListAsync(ct);

        if (stocked.Count < 2)
            return;

        var uomByItem = await dbContext.Items.AsNoTracking()
            .Where(i => stocked.Select(x => x.ItemId).Contains(i.Id))
            .Select(i => new { i.Id, i.BaseUomId })
            .ToDictionaryAsync(i => i.Id, i => i.BaseUomId, ct);

        var now = DateTimeOffset.UtcNow;

        dbContext.ReturnTransactions.Add(ReturnTransaction.Create(
            id => $"SEED-RET-{id.ToString()[^8..]}",
            ReturnType.DepartmentToWarehouse,
            stocked[0].ItemId,
            2m,
            uomByItem[stocked[0].ItemId],
            mainWarehouseId,
            now.AddDays(-1),
            "Ward over-ordered; packs never left the trolley.",
            ReturnedCondition.SealedUnopened,
            stockLotId: stocked[0].StockLotId,
            sourceDocumentReference: "SEED-DRQ"));

        dbContext.ReturnTransactions.Add(ReturnTransaction.Create(
            id => $"SEED-RET-{id.ToString()[^8..]}",
            ReturnType.PharmacyReturn,
            stocked[1].ItemId,
            1m,
            uomByItem[stocked[1].ItemId],
            mainWarehouseId,
            now.AddHours(-6),
            "Outer packaging crushed in transit; contents not verified.",
            ReturnedCondition.Damaged,
            stockLotId: stocked[1].StockLotId,
            evidenceNote: "Photograph filed with the pharmacy incident log."));

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds the picking rules a hospital would actually configure: expiry-driven categories run
    /// first-expired-first-out with a real shelf-life floor, and non-expiring consumables run
    /// first-in-first-out. Categories the seeder does not know about are left to the system default,
    /// which is already FEFO.
    /// </summary>
    private static async Task SeedPickingPoliciesAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        if (await dbContext.PickingStrategyPolicies.AnyAsync(ct))
            return;

        var categoriesByCode = await dbContext.ItemCategories.AsNoTracking()
            .Select(c => new { c.Code, c.Id })
            .ToDictionaryAsync(c => c.Code, c => c.Id, ct);

        // (category code, strategy, minimum shelf life in days, refuse below the minimum)
        (string Code, PickingStrategy Strategy, int? MinimumShelfLifeDays, bool Block)[] policies =
        [
            // Medicines going to a ward need enough life left to be finished before they expire.
            ("MED", PickingStrategy.Fefo, 90, true),
            // Reagents are dated but a short-dated batch is usable today, so this only flags.
            ("LAB", PickingStrategy.Fefo, 30, false),
            // Sterile supplies carry an expiry once packaged, and a short-dated one should not go
            // out to theatre.
            ("SURG", PickingStrategy.Fefo, 60, true),
            // These do not expire in practice; oldest stock should still move first.
            ("CONS", PickingStrategy.Fifo, null, false),
            ("PPE", PickingStrategy.Fifo, null, false),
        ];

        foreach (var (code, strategy, minimumShelfLifeDays, block) in policies)
        {
            if (!categoriesByCode.TryGetValue(code, out var categoryId))
                continue;

            dbContext.PickingStrategyPolicies.Add(PickingStrategyPolicy.Create(
                strategy, categoryId,
                minimumShelfLifeDays: minimumShelfLifeDays,
                blockBelowMinimumShelfLife: block,
                notes: "Seeded default."));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds one department requisition through its whole life and one transfer that arrives short, so
    /// the distribution screens open with real material rather than empty tables: a picked-and-issued
    /// request sitting in transit awaiting the ward's confirmation, and a transfer with an unresolved
    /// variance for someone to account for.
    /// </summary>
    private static async Task SeedDistributionHistoryAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.DepartmentRequisitions.AnyAsync(ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId)
            || !warehousesByCode.TryGetValue("PHARM", out var pharmacyWarehouseId))
        {
            return;
        }

        // Only seed against items the main store actually holds, so the issue does not overdraw stock
        // that the procurement seeder never received.
        var stocked = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == mainWarehouseId && b.StockStatus == StockStatus.Available && b.QuantityOnHand >= 10)
            .Select(b => new { b.ItemId, b.StockLotId, b.QuantityOnHand })
            .Take(2)
            .ToListAsync(ct);

        if (stocked.Count < 2)
            return;

        var staffUserId = await dbContext.AppUsers.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct) ?? Guid.CreateVersion7();

        // A second identity for the receiving side: custody handover means nothing if one person
        // signs for both ends (spec §15.3).
        var receiverUserId = Guid.CreateVersion7();
        var requestedAt = DateTimeOffset.UtcNow.AddDays(-3);

        var requisitionItem = stocked[0];

        var requisition = DepartmentRequisition.Create(
            id => $"SEED-DRQ-{id.ToString()[^8..]}",
            pharmacyWarehouseId,
            mainWarehouseId,
            DepartmentRequisitionPriority.Routine,
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2),
            requestedByUserId: staffUserId,
            notes: "Weekly pharmacy top-up.");

        // Ask for more than the store can send, so the ward screens show a real backorder.
        var requestedQuantity = requisitionItem.QuantityOnHand + 5m;
        var issuedQuantity = requisitionItem.QuantityOnHand;

        var requisitionLine = requisition.AddLine(requisitionItem.ItemId, requestedQuantity);
        requisition.Submit();
        requisition.RecordApprovalOutcome(approved: true);

        dbContext.DepartmentRequisitions.Add(requisition);
        await dbContext.SaveChangesAsync(ct);

        var lotNumber = requisitionItem.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(ct)
            : null;

        var pickList = PickList.Create(
            id => $"SEED-PCK-{id.ToString()[^8..]}", requisition.Id, mainWarehouseId, staffUserId);

        var pickLine = pickList.AddLine(
            requisitionLine.Id, requisitionItem.ItemId, requestedQuantity,
            requisitionItem.StockLotId, lotNumber);

        pickList.ConfirmPick(
            pickLine.Id, issuedQuantity, requisitionItem.StockLotId, lotNumber, null, null, null);
        pickList.Complete(requestedAt.AddHours(2));

        requisition.StartPicking();
        requisition.RecordIssue(requisitionLine.Id, issuedQuantity);
        requisition.MarkIssued(staffUserId, requestedAt.AddHours(2));

        dbContext.PickLists.Add(pickList);

        AddStatusLeg(dbContext, InventoryTransactionType.TransferInTransitOut, StockStatus.Available,
            requisitionItem.ItemId, mainWarehouseId, issuedQuantity, requisition.Number, "DEPARTMENT_ISSUE",
            lotNumber, requisitionItem.StockLotId);

        AddStatusLeg(dbContext, InventoryTransactionType.TransferIn, StockStatus.InTransit,
            requisitionItem.ItemId, pharmacyWarehouseId, issuedQuantity, requisition.Number, "DEPARTMENT_ISSUE",
            lotNumber, requisitionItem.StockLotId);

        await dbContext.SaveChangesAsync(ct);

        // A transfer that arrives one unit short, left unresolved so the discrepancy screen has content.
        var transferItem = stocked[1];
        var dispatchedQuantity = 10m;

        var transferLotNumber = transferItem.StockLotId is { } transferLotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == transferLotId).Select(l => l.LotNumber).FirstOrDefaultAsync(ct)
            : null;

        var transfer = StockTransfer.Create(
            id => $"SEED-STR-{id.ToString()[^8..]}", mainWarehouseId, pharmacyWarehouseId,
            referenceNumber: "SEED-VAN-01", requestedByUserId: staffUserId,
            notes: "Routine van run.");

        var transferLine = transfer.AddLine(
            transferItem.ItemId, dispatchedQuantity, transferItem.StockLotId, transferLotNumber);

        transfer.Submit();
        transfer.RecordApprovalOutcome(approved: true);
        transfer.RecordDispatch(transferLine.Id, dispatchedQuantity);
        transfer.MarkDispatched(staffUserId, requestedAt.AddDays(1));
        transfer.RecordReceipt(transferLine.Id, dispatchedQuantity - 1m);
        transfer.ConfirmReceipt(receiverUserId, requestedAt.AddDays(1).AddHours(3));

        dbContext.StockTransfers.Add(transfer);

        AddStatusLeg(dbContext, InventoryTransactionType.TransferInTransitOut, StockStatus.Available,
            transferItem.ItemId, mainWarehouseId, dispatchedQuantity, transfer.Number, "TRANSFER_DISPATCH",
            transferLotNumber, transferItem.StockLotId);

        AddStatusLeg(dbContext, InventoryTransactionType.TransferIn, StockStatus.InTransit,
            transferItem.ItemId, pharmacyWarehouseId, dispatchedQuantity, transfer.Number, "TRANSFER_DISPATCH",
            transferLotNumber, transferItem.StockLotId);

        AddStatusLeg(dbContext, InventoryTransactionType.StatusChangeOut, StockStatus.InTransit,
            transferItem.ItemId, pharmacyWarehouseId, dispatchedQuantity - 1m, transfer.Number, "TRANSFER_RECEIPT",
            transferLotNumber, transferItem.StockLotId);

        AddStatusLeg(dbContext, InventoryTransactionType.StatusChangeIn, StockStatus.Available,
            transferItem.ItemId, pharmacyWarehouseId, dispatchedQuantity - 1m, transfer.Number, "TRANSFER_RECEIPT",
            transferLotNumber, transferItem.StockLotId);

        await dbContext.SaveChangesAsync(ct);
    }

    private static void AddStatusLeg(
        ApplicationDbContext dbContext,
        InventoryTransactionType type,
        StockStatus status,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        string reference,
        string reasonCode,
        string? lotNumber,
        Guid? stockLotId)
    {
        if (quantity <= 0)
            return;

        dbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            type, itemId, warehouseId, quantity,
            referenceNumber: reference,
            reasonCode: reasonCode,
            lotNumber: lotNumber,
            stockLotId: stockLotId,
            stockStatus: status));
    }

    /// <summary>
    /// (supplier code, PO number, (item code, ordered qty, unit cost)[]). Each PO is fully received
    /// so the purchase-order list, goods-receipt list, supplier scorecards, and stock-valuation
    /// report (which needs a recorded GoodsReceiptLine.UnitCost) all have real data. Faithfully
    /// mirrors CreateGoodsReceiptCommandHandler's sequence: Draft -> Submit -> Approve -> record
    /// receipt per line + post one Receipt ledger transaction per line.
    /// </summary>
    /// <summary>
    /// Seeds one active supplier contract (spec §27.2) covering the pharmaceutical supplier's main
    /// lines, plus a lapsed one so the "expired but still readable" case from §27.3 has an example.
    ///
    /// The contract prices ITM-AMOX250 at 0.10 while the seeded purchase order pays 0.11, which is a
    /// 10% departure -- above tolerance, so a fresh database opens the variance worklist with a real
    /// flagged line rather than an empty table nobody can evaluate.
    /// </summary>
    private static async Task SeedSupplierContractsAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Guid> itemsByCode,
        IReadOnlyDictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.SupplierContracts.AnyAsync(ct))
            return;

        var supplier = await dbContext.Suppliers.FirstOrDefaultAsync(s => s.Code == "SUP-PHARMA", ct);
        var gulf = await dbContext.Suppliers.FirstOrDefaultAsync(s => s.Code == "SUP-GULF", ct);

        if (supplier is null || gulf is null)
            return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contractStart = today.AddMonths(-6);

        var active = SupplierContract.Create(
            "SEED-CT-0001", supplier.Id, "ILS", contractStart, today.AddMonths(6),
            paymentTerms: "Net 60 days from invoice date.",
            deliveryTerms: "DDP, delivered to the main store loading bay.",
            notes: "Annual pharmaceutical supply agreement.");

        var contractLines = new List<SupplierContractLine>();
        var volumeBreaks = new List<SupplierContractVolumeBreak>();

        // Priced under what the seeded PO paid, so the variance is genuine rather than contrived.
        contractLines.Add(active.AddLine(itemsByCode["ITM-AMOX250"], 0.10m, contractStart, minimumOrderQuantity: 500m));

        // Priced exactly on contract, so the worklist has a comparison and not only exceptions.
        var paracetamol = active.AddLine(itemsByCode["ITM-PARA500"], 0.04m, contractStart, minimumOrderQuantity: 1000m);
        contractLines.Add(paracetamol);
        volumeBreaks.Add(paracetamol.AddVolumeBreak(5000m, 0.035m));

        contractLines.Add(active.AddLine(itemsByCode["ITM-NACL09"], 1.35m, contractStart));
        active.Activate();

        // An agreement whose window has passed. It stays readable and must never be priced against
        // (spec §27.3) -- the case worth having on a demo database because it is easy to get wrong.
        var lapsed = SupplierContract.Create(
            "SEED-CT-0002", gulf.Id, "ILS", today.AddMonths(-24), today.AddMonths(-6),
            paymentTerms: "Net 30 days.",
            facilityWarehouseId: warehousesByCode["MAIN"],
            notes: "Prior-year consumables agreement; superseded and not renewed.");

        contractLines.Add(lapsed.AddLine(itemsByCode["ITM-GLOVE-M"], 3.90m, today.AddMonths(-24)));
        lapsed.Activate();

        dbContext.SupplierContracts.Add(active);
        dbContext.SupplierContracts.Add(lapsed);
        dbContext.SupplierContractLines.AddRange(contractLines);
        dbContext.SupplierContractVolumeBreaks.AddRange(volumeBreaks);

        // A supplier under a recorded sanction (spec §26.1), so the standing field is not uniformly
        // "Approved" on a fresh database.
        var lab = await dbContext.Suppliers.FirstOrDefaultAsync(s => s.Code == "SUP-LABTEC", ct);
        lab?.SetStanding(
            SupplierStanding.Restricted, today.AddMonths(-2),
            "Two late deliveries in the last quarter; under commercial review.");

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds the supplier-item relationships (spec §26.1, §27.1) with the lead times replenishment
    /// planning needs. Without these the planner has no lead time for anything, so every suggestion
    /// would report a null lead time and cover no demand across the delivery window -- which would
    /// make the feature look broken on a fresh database rather than merely unconfigured.
    /// </summary>
    private static async Task SeedSupplierItemsAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Guid> itemsByCode,
        CancellationToken ct)
    {
        if (await dbContext.SupplierItems.AnyAsync(ct))
            return;

        // Pharmaceuticals come from further away than consumables, which is the kind of difference a
        // planner is meant to see reflected in the recommended quantity.
        (string SupplierCode, string ItemCode, int LeadTimeDays, bool Preferred)[] relationships =
        [
            ("SUP-PHARMA", "ITM-PARA500", 21, true),
            ("SUP-PHARMA", "ITM-AMOX250", 21, true),
            ("SUP-PHARMA", "ITM-NACL09", 14, true),
            ("SUP-GULF", "ITM-GLOVE-M", 7, true),
            ("SUP-GULF", "ITM-GLOVE-L", 7, true),
            ("SUP-GULF", "ITM-MASK-SURG", 7, true),
            ("SUP-GULF", "ITM-MASK-N95", 10, true),
            ("SUP-GULF", "ITM-GAUZE", 5, true),
            ("SUP-GULF", "ITM-ALCOHOL", 5, true),
            ("SUP-GULF", "ITM-SYR-5ML", 7, true),
            ("SUP-LABTEC", "ITM-CBC-REA", 30, true),
            ("SUP-LABTEC", "ITM-GLUCOSE", 30, true),
        ];

        var suppliersByCode = await dbContext.Suppliers
            .ToDictionaryAsync(s => s.Code, s => s.Id, ct);

        foreach (var (supplierCode, itemCode, leadTimeDays, preferred) in relationships)
        {
            if (!suppliersByCode.TryGetValue(supplierCode, out var supplierId)
                || !itemsByCode.TryGetValue(itemCode, out var itemId))
            {
                continue;
            }

            dbContext.SupplierItems.Add(SupplierItem.Create(
                supplierId, itemId, leadTimeDays: leadTimeDays, isApproved: true, isPreferred: preferred));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Runs the planner once at seed time (spec §19.1), so the suggestions screen opens with real
    /// recommendations -- each carrying the inputs it was computed from -- rather than an empty
    /// worklist that says nothing about whether planning works.
    /// </summary>
    private static async Task SeedReplenishmentSuggestionsAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        if (await dbContext.ReplenishmentSuggestions.AnyAsync(ct))
            return;

        var planned = await ReplenishmentPlanner.PlanAsync(dbContext, null, ct);

        foreach (var p in planned)
        {
            dbContext.ReplenishmentSuggestions.Add(ReplenishmentSuggestion.Create(
                p.ItemId, p.WarehouseId, p.Action, p.SuggestedQuantity, p.QuantityOnHand, p.ReorderPoint,
                p.ParQuantity, p.SafetyStock, p.AverageDailyConsumption, ReplenishmentPlanner.ConsumptionWindowDays,
                p.LeadTimeDays, p.OnOrderQuantity, p.ReservedQuantity, p.LeadTimeDemand));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds a blind full-inventory count with a line that was recounted (spec §23.1, §23.2), so the
    /// counting screens open on the scenario §43 actually asks for: a blind count, a variance, a
    /// recount, and a decision still to make. A pair of full bins and no variance would demonstrate
    /// nothing.
    /// </summary>
    private static async Task SeedBlindCountAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Guid> itemsByCode,
        IReadOnlyDictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        if (await dbContext.CycleCounts.AnyAsync(c => c.IsBlind, ct))
            return;

        if (!warehousesByCode.TryGetValue("MAIN", out var mainWarehouseId))
            return;

        var count = CycleCount.Create(
            _ => "SEED-CC-BLIND-01",
            mainWarehouseId,
            DateOnly.FromDateTime(DateTime.UtcNow),
            notes: "Quarter-end blind count of the high-value shelf.");

        count.Configure(StockCountType.FullInventoryCount, isBlind: true);

        (string Code, decimal Expected)[] lines =
        [
            ("ITM-PARA500", 2400m),
            ("ITM-AMOX250", 1200m),
            ("ITM-CBC-REA", 18m),
        ];

        foreach (var (code, expected) in lines)
        {
            if (itemsByCode.TryGetValue(code, out var itemId))
                count.AddLine(itemId, expected);
        }

        if (count.Lines.Count == 0)
            return;

        count.Start(resnapshotExpectedQuantities: false);

        // First line counts short, gets recounted, and the recount confirms the shortfall -- the case
        // where a variance is real rather than a counting mistake.
        var short_line = count.Lines.First();
        count.RecordCount(short_line.Id, 2385m);
        count.Recount(short_line.Id, 2385m, "Variance of 15 on a controlled item; recounted with a supervisor.");

        // The rest count clean, so the screen shows the contrast.
        foreach (var line in count.Lines.Skip(1))
            count.RecordCount(line.Id, line.ExpectedQuantity);

        dbContext.CycleCounts.Add(count);
        await dbContext.SaveChangesAsync(ct);
    }

    private static readonly (string SupplierCode, string PoNumber, (string ItemCode, decimal Qty, decimal UnitCost)[] Lines)[] PurchaseOrders =
    [
        ("SUP-PHARMA", "SEED-PO-0001",
        [
            ("ITM-PARA500", 3000m, 0.04m),
            ("ITM-AMOX250", 1500m, 0.11m),
            ("ITM-NACL09", 400m, 1.35m),
        ]),
        ("SUP-GULF", "SEED-PO-0002",
        [
            ("ITM-GLOVE-M", 200m, 4.20m),
            ("ITM-MASK-SURG", 300m, 2.10m),
            ("ITM-SYR-5ML", 250m, 3.60m),
            ("ITM-GAUZE", 400m, 0.90m),
        ]),
        ("SUP-LABTEC", "SEED-PO-0003",
        [
            ("ITM-CBC-REA", 20m, 145.00m),
            ("ITM-GLUCOSE", 30m, 22.50m),
        ]),
    ];

    private static async Task SeedProcurementHistoryAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        var existingPoNumbers = await dbContext.PurchaseOrders.Select(p => p.Number).ToListAsync(ct);
        var suppliersByCode = await dbContext.Suppliers.ToDictionaryAsync(s => s.Code, s => s.Id, ct);
        var procuredItemCodes = PurchaseOrders.SelectMany(po => po.Lines.Select(l => l.ItemCode)).Distinct().ToList();
        var itemsById = await dbContext.Items
            .Where(i => procuredItemCodes.Contains(i.Code))
            .Select(i => new { i.Id, i.Code, i.LotTrackingRequired, i.ExpiryTrackingRequired })
            .ToDictionaryAsync(i => i.Id, ct);

        var mainWarehouseId = warehousesByCode["MAIN"];
        var receivedAt = DateTimeOffset.UtcNow.AddDays(-14);
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

        var grNumber = 1;

        // One running cost state per item and warehouse, carried across the whole seeding loop so a
        // second delivery of the same item blends into the average rather than starting a new one.
        var costStatesByPair = new Dictionary<(Guid ItemId, Guid WarehouseId), ItemCostState>();

        foreach (var (supplierCode, poNumber, lines) in PurchaseOrders)
        {
            if (existingPoNumbers.Contains(poNumber))
                continue;

            var po = PurchaseOrder.Create(poNumber, suppliersByCode[supplierCode], mainWarehouseId);

            foreach (var (itemCode, qty, unitCost) in lines)
                po.AddLine(itemsByCode[itemCode], qty, unitCost: unitCost);

            po.Submit();
            // Development-only demo data: there is no authenticated approver to record.
            po.Approve(approvedByUserId: null, DateTimeOffset.UtcNow);

            // The seeder builds purchase orders directly rather than through the command handler, so
            // the contract price check has to be run here too -- otherwise the seeded orders would be
            // the only ones in the system that were never priced against their contract.
            await ContractPricingService.ApplyAsync(dbContext, po, DateOnly.FromDateTime(DateTime.UtcNow), ct);

            dbContext.PurchaseOrders.Add(po);
            // Persist so PurchaseOrderLine.Id values are generated before the goods receipt
            // references them -- the same ordering CreateGoodsReceiptCommandHandler relies on.
            await dbContext.SaveChangesAsync(ct);

            // Every third seeded delivery arrives imperfectly, so the receiving screens have
            // realistic material to show: a batch split across two lots, a damaged carton, and a
            // cold-chain reading that is out of range.
            var isProblemDelivery = grNumber % 3 == 0;

            var receipt = GoodsReceipt.Create(
                _ => $"SEED-GRN-{grNumber++:0000}",
                po.Id,
                mainWarehouseId,
                receivedAt,
                poNumber,
                deliveryNoteNumber: $"DN-{poNumber}",
                invoiceReference: $"INV-{poNumber}",
                packageCondition: isProblemDelivery ? PackageCondition.MinorDamage : PackageCondition.Intact,
                packageConditionNote: isProblemDelivery ? "One carton crushed at the corner; contents checked." : null,
                recordedTemperatureCelsius: isProblemDelivery ? 9.4m : 4.2m,
                coldChainIntact: !isProblemDelivery);

            foreach (var poLine in po.Lines)
            {
                var flags = itemsById[poLine.ItemId];
                po.RecordReceipt(poLine.Id, poLine.OrderedQuantity);

                var lotPrefix = $"LOT-{receivedAt:yyyyMM}-{flags.Code[^4..]}";

                // A problem delivery's first line arrives as two lots with different expiry dates --
                // the multi-batch case the single-lot receiving screen could not previously record.
                var batches = isProblemDelivery && poLine.Id == po.Lines.First().Id && poLine.OrderedQuantity >= 2
                    ? new[]
                    {
                        (Quantity: Math.Floor(poLine.OrderedQuantity / 2), Suffix: "-A", Expiry: expiryDate),
                        (Quantity: poLine.OrderedQuantity - Math.Floor(poLine.OrderedQuantity / 2), Suffix: "-B", Expiry: expiryDate.AddMonths(6)),
                    }
                    : [(Quantity: poLine.OrderedQuantity, Suffix: string.Empty, Expiry: expiryDate)];

                foreach (var batch in batches)
                {
                    var lotNumber = flags.LotTrackingRequired ? lotPrefix + batch.Suffix : null;
                    var batchExpiry = flags.ExpiryTrackingRequired ? batch.Expiry : (DateOnly?)null;

                    receipt.AddLine(
                        poLine.Id, poLine.ItemId, batch.Quantity, unitCost: poLine.UnitCost,
                        lotNumber: lotNumber, expiryDate: batchExpiry,
                        manufacturingDate: batchExpiry?.AddYears(-2));

                    var receiptTransaction = InventoryTransaction.Create(
                        InventoryTransactionType.Receipt,
                        poLine.ItemId,
                        mainWarehouseId,
                        batch.Quantity,
                        referenceNumber: receipt.Number,
                        lotNumber: lotNumber,
                        expiryDate: batchExpiry,
                        stockStatus: StockStatus.PendingInspection);

                    dbContext.InventoryTransactions.Add(receiptTransaction);

                    // Cost the seeded receipts (spec §25) so the valuation report opens on a real
                    // weighted average rather than on the last-receipt-price fallback. Items ordered
                    // across two POs at different prices produce a genuinely blended cost here, which
                    // is the case worth being able to see on a demo database.
                    if (poLine.UnitCost is { } seededUnitCost and > 0)
                    {
                        var costState = costStatesByPair.TryGetValue((poLine.ItemId, mainWarehouseId), out var existing)
                            ? existing
                            : costStatesByPair[(poLine.ItemId, mainWarehouseId)] =
                                ItemCostState.Create(poLine.ItemId, mainWarehouseId, po.Currency ?? "ILS");

                        costState.ReceiveAt(batch.Quantity, seededUnitCost);
                        receiptTransaction.ApplyCost(seededUnitCost, CostMethod.ReceiptCost);
                    }
                }
            }

            if (isProblemDelivery)
            {
                var damagedLine = receipt.Lines.First();

                receipt.AddDiscrepancy(
                    damagedLine.Id,
                    ReceiptDiscrepancyType.DamagedGoods,
                    "One carton crushed in transit; contents inspected and set aside.",
                    expectedQuantity: damagedLine.Quantity,
                    actualQuantity: damagedLine.Quantity,
                    damagedQuantity: Math.Min(2m, damagedLine.Quantity));

                receipt.AddDiscrepancy(
                    null,
                    ReceiptDiscrepancyType.TemperatureDeviation,
                    "Cold-chain logger read 9.4 C on arrival, above the 2-8 C range.",
                    recordedTemperatureCelsius: 9.4m);
            }

            dbContext.GoodsReceipts.Add(receipt);

            foreach (var costState in costStatesByPair.Values.Where(c => dbContext.Entry(c).State == EntityState.Detached))
                dbContext.ItemCostStates.Add(costState);

            await dbContext.SaveChangesAsync(ct);

            await SeedQualityOutcomeAsync(dbContext, receipt, mainWarehouseId, suppliersByCode[supplierCode], po.Id, isProblemDelivery, ct);
        }
    }

    /// <summary>
    /// Walks each seeded receipt through quality so the module does not start with everything stuck
    /// in PendingInspection. Clean deliveries are accepted outright; problem deliveries are partially
    /// rejected, which leaves quarantined stock for the quarantine screen and a completed supplier
    /// return for the returns screen.
    /// </summary>
    private static async Task SeedQualityOutcomeAsync(
        ApplicationDbContext dbContext,
        GoodsReceipt receipt,
        Guid warehouseId,
        Guid supplierId,
        Guid purchaseOrderId,
        bool isProblemDelivery,
        CancellationToken ct)
    {
        var inspectedAt = receipt.ReceivedAt.AddDays(1);

        // Seeded receipts have no recorded receiver, so any real user satisfies the inspector-is-not-
        // the-receiver rule; using an existing account keeps the inspector name renderable on screen.
        var inspectorUserId = await dbContext.AppUsers.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct) ?? Guid.CreateVersion7();

        var inspection = QualityInspection.Create(
            id => $"SEED-QI-{id.ToString()[^8..]}",
            receipt.Id,
            inspectorUserId,
            inspectedAt,
            isProblemDelivery ? "Damaged carton and temperature excursion assessed at inspection." : null);

        foreach (var line in receipt.Lines)
        {
            // Reject a quarter of the first batch on a problem delivery, leave the rest clean.
            var rejected = isProblemDelivery && line.Id == receipt.Lines.First().Id
                ? Math.Floor(line.Quantity / 4)
                : 0m;

            inspection.AddLine(
                line.Id, line.ItemId, line.Quantity,
                acceptedQuantity: line.Quantity - rejected,
                rejectedQuantity: rejected,
                damagedQuantity: rejected,
                temperatureDeviation: isProblemDelivery,
                disposition: rejected > 0 ? RejectedMaterialDisposition.SupplierReturn : RejectedMaterialDisposition.Pending);
        }

        inspection.Complete(allReceiptLinesInspected: true, purchaseOrderId);
        receipt.RecordInspection(allLinesInspected: true);
        dbContext.QualityInspections.Add(inspection);

        foreach (var line in inspection.Lines)
        {
            var receiptLine = receipt.Lines.First(l => l.Id == line.GoodsReceiptLineId);

            AddLedgerEntry(dbContext, InventoryTransactionType.StatusChangeOut, StockStatus.PendingInspection,
                line.AcceptedQuantity + line.RejectedQuantity, line.ItemId, warehouseId, receiptLine, inspection.Number);

            if (line.AcceptedQuantity > 0)
            {
                AddLedgerEntry(dbContext, InventoryTransactionType.QuarantineRelease, StockStatus.Available,
                    line.AcceptedQuantity, line.ItemId, warehouseId, receiptLine, inspection.Number);
            }

            if (line.RejectedQuantity > 0)
            {
                AddLedgerEntry(dbContext, InventoryTransactionType.StatusChangeIn, line.RejectedIntoStatus,
                    line.RejectedQuantity, line.ItemId, warehouseId, receiptLine, inspection.Number);
            }
        }

        await dbContext.SaveChangesAsync(ct);

        var rejectedLines = inspection.Lines.Where(l => l.RejectedQuantity > 0).ToList();

        if (rejectedLines.Count == 0)
            return;

        var supplierReturn = SupplierReturn.Create(
            id => $"SEED-SRN-{id.ToString()[^8..]}",
            supplierId,
            warehouseId,
            SupplierReturnReason.QualityRejection,
            receipt.Id,
            purchaseOrderId,
            inspection.Id,
            referenceNumber: $"RMA-{receipt.Number}",
            notes: "Damaged units returned against the quality rejection.");

        foreach (var line in rejectedLines)
        {
            var receiptLine = receipt.Lines.First(l => l.Id == line.GoodsReceiptLineId);

            supplierReturn.AddLine(
                line.ItemId, line.RejectedQuantity, StockStatus.Rejected,
                receiptLine.StockLotId, receiptLine.LotNumber, stockSerialId: null,
                receiptLine.LocationId, receiptLine.UnitCost, "Crushed in transit.");

            AddLedgerEntry(dbContext, InventoryTransactionType.Issue, StockStatus.Rejected,
                line.RejectedQuantity, line.ItemId, warehouseId, receiptLine, supplierReturn.Number, "SUPPLIER_RETURN");
        }

        supplierReturn.Complete(inspectorUserId, inspectedAt.AddDays(1));
        dbContext.SupplierReturns.Add(supplierReturn);

        await dbContext.SaveChangesAsync(ct);
    }

    private static void AddLedgerEntry(
        ApplicationDbContext dbContext,
        InventoryTransactionType type,
        StockStatus status,
        decimal quantity,
        Guid itemId,
        Guid warehouseId,
        GoodsReceiptLine receiptLine,
        string reference,
        string reasonCode = "QUALITY_INSPECTION")
    {
        if (quantity <= 0)
            return;

        dbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            type, itemId, warehouseId, quantity,
            locationId: receiptLine.LocationId,
            referenceNumber: reference,
            reasonCode: reasonCode,
            lotNumber: receiptLine.LotNumber,
            expiryDate: receiptLine.ExpiryDate,
            stockLotId: receiptLine.StockLotId,
            stockStatus: status));
    }

    private static async Task<Dictionary<string, Guid>> SeedUnitsAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.UnitsOfMeasure.Select(u => u.Code).ToListAsync(ct);

        foreach (var (code, name, arabicName) in Units)
        {
            if (existing.Contains(code))
                continue;

            dbContext.UnitsOfMeasure.Add(UnitOfMeasure.Create(code, name, arabicName));
        }

        await dbContext.SaveChangesAsync(ct);
        return await dbContext.UnitsOfMeasure.ToDictionaryAsync(u => u.Code, u => u.Id, ct);
    }

    private static async Task<Dictionary<string, Guid>> SeedCategoriesAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.ItemCategories.Select(c => c.Code).ToListAsync(ct);

        foreach (var (code, name, arabicName) in Categories)
        {
            if (existing.Contains(code))
                continue;

            dbContext.ItemCategories.Add(ItemCategory.Create(code, name, arabicName));
        }

        await dbContext.SaveChangesAsync(ct);
        return await dbContext.ItemCategories.ToDictionaryAsync(c => c.Code, c => c.Id, ct);
    }

    private static async Task<Dictionary<string, ItemTag>> SeedTagsAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.ItemTags.Select(t => t.Name).ToListAsync(ct);

        foreach (var (name, arabicName) in Tags)
        {
            if (existing.Contains(name))
                continue;

            dbContext.ItemTags.Add(ItemTag.Create(name, arabicName));
        }

        await dbContext.SaveChangesAsync(ct);
        return await dbContext.ItemTags.ToDictionaryAsync(t => t.Name, ct);
    }

    private static async Task<Dictionary<string, Guid>> SeedWarehousesAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.Warehouses.Select(w => w.Code).ToListAsync(ct);

        foreach (var (code, name, arabicName) in Warehouses)
        {
            if (existing.Contains(code))
                continue;

            var (type, isDepartment) = code switch
            {
                "MAIN" => (WarehouseType.MainWarehouse, false),
                "COLD" => (WarehouseType.ColdStorage, false),
                "PHARM" => (WarehouseType.DepartmentalStore, true),
                _ => (WarehouseType.DepartmentalStore, true),
            };

            var warehouse = Warehouse.Create(code, name, type, arabicName, isDepartmentDestination: isDepartment);
            dbContext.Warehouses.Add(warehouse);
        }

        await dbContext.SaveChangesAsync(ct);

        var warehousesByCode = await dbContext.Warehouses.ToDictionaryAsync(w => w.Code, w => w.Id, ct);
        await SeedMainWarehouseLocationsAsync(dbContext, warehousesByCode["MAIN"], ct);
        return warehousesByCode;
    }

    private static async Task SeedMainWarehouseLocationsAsync(ApplicationDbContext dbContext, Guid mainWarehouseId, CancellationToken ct)
    {
        var existing = await dbContext.WarehouseLocations
            .Where(l => l.WarehouseId == mainWarehouseId)
            .Select(l => l.Code)
            .ToListAsync(ct);

        (string Code, string Name, string ArabicName)[] locations =
        [
            ("A1", "Aisle A - Bay 1", "الممر أ - الحيّز 1"),
            ("A2", "Aisle A - Bay 2", "الممر أ - الحيّز 2"),
            ("B1", "Aisle B - Bay 1", "الممر ب - الحيّز 1"),
            ("FRIDGE", "Refrigerated Cabinet", "خزانة مبردة"),
        ];

        foreach (var (code, name, arabicName) in locations)
        {
            if (existing.Contains(code))
                continue;

            dbContext.WarehouseLocations.Add(WarehouseLocation.Create(mainWarehouseId, code, name, arabicName));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    private static async Task SeedSuppliersAsync(ApplicationDbContext dbContext, CancellationToken ct)
    {
        var existing = await dbContext.Suppliers.Select(s => s.Code).ToListAsync(ct);

        foreach (var (code, name, arabicName) in Suppliers)
        {
            if (existing.Contains(code))
                continue;

            dbContext.Suppliers.Add(Supplier.Create(code, name, arabicName: arabicName));
        }

        await dbContext.SaveChangesAsync(ct);
    }

    private static async Task<Dictionary<string, Guid>> SeedItemsAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> unitsByCode,
        Dictionary<string, Guid> categoriesByCode,
        Dictionary<string, ItemTag> tagsByName,
        CancellationToken ct)
    {
        var existing = await dbContext.Items.Select(i => i.Code).ToListAsync(ct);

        foreach (var row in Items)
        {
            if (existing.Contains(row.Code))
                continue;

            var item = Item.Create(
                row.Code,
                row.Name,
                categoriesByCode[row.CategoryCode],
                unitsByCode[row.UnitCode],
                arabicName: row.ArabicName,
                lotTrackingRequired: row.Lot,
                expiryTrackingRequired: row.Expiry,
                minQuantity: row.MinQty,
                unitsPerCarton: row.UnitsPerCarton,
                serialTrackingRequired: row.Type is ItemType.DeviceAsset or ItemType.Implant,
                type: row.Type);

            foreach (var tagName in row.Tags)
                item.AddTag(tagsByName[tagName]);

            dbContext.Items.Add(item);
        }

        await dbContext.SaveChangesAsync(ct);
        return await dbContext.Items.ToDictionaryAsync(i => i.Code, i => i.Id, ct);
    }

    private static async Task SeedOpeningBalancesAsync(
        ApplicationDbContext dbContext,
        Dictionary<string, Guid> itemsByCode,
        Dictionary<string, Guid> warehousesByCode,
        CancellationToken ct)
    {
        // One OpeningBalance ledger row per seeded item in the main store. Guard on "any
        // OpeningBalance transaction already exists for this item+warehouse" so re-running the
        // seeder never double-posts stock.
        var mainWarehouseId = warehousesByCode["MAIN"];

        var itemsWithOpeningBalance = await dbContext.InventoryTransactions
            .Where(t => t.Type == InventoryTransactionType.OpeningBalance && t.WarehouseId == mainWarehouseId)
            .Select(t => t.ItemId)
            .ToListAsync(ct);

        var alreadyPosted = itemsWithOpeningBalance.ToHashSet();
        var openingDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);

        foreach (var row in Items)
        {
            var itemId = itemsByCode[row.Code];

            if (alreadyPosted.Contains(itemId) || row.OpeningBalance <= 0)
                continue;

            // A handful of expiry-tracked items get a near-term expiry date so the expiring-stock
            // report is not empty; the rest get a comfortable shelf life.
            var nearExpiry = row.Code is "ITM-INSUL" or "ITM-CBC-REA" or "ITM-GLUCOSE";
            DateOnly? expiry = row.Expiry
                ? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(nearExpiry ? 40 : 300)
                : null;

            var lotNumber = row.Lot ? $"LOT-{openingDate:yyyyMM}-{row.Code[^4..]}" : null;

            // A real StockLot row, not just a lot number on the transaction. Everything that works
            // off batches -- expiry, recall, consignment, the trace chain -- keys on StockLotId, and
            // a loose string leaves all of it with nothing to find.
            Guid? stockLotId = null;
            if (lotNumber is not null)
            {
                var lot = StockLot.Create(itemId, lotNumber, expiryDate: expiry);
                dbContext.StockLots.Add(lot);
                stockLotId = lot.Id;
            }

            dbContext.InventoryTransactions.Add(InventoryTransaction.Create(
                InventoryTransactionType.OpeningBalance,
                itemId,
                mainWarehouseId,
                row.OpeningBalance,
                referenceNumber: "SEED-OPENING",
                reasonCode: "OPENING_BALANCE",
                lotNumber: lotNumber,
                stockLotId: stockLotId,
                expiryDate: expiry));
        }

        // A few items are seeded below their reorder point on purpose (ITM-GLOVE-L, ITM-MASK-N95,
        // ITM-GOWN, ITM-SCALPEL, ITM-GLUCOSE, ITM-ALCOHOL) so the shortage report is not empty.
        await dbContext.SaveChangesAsync(ct);
    }
}
