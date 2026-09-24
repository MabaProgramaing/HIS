using GreenLand.Application.Features.Search;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The palette's search (HIS-063): a kind the caller may not read is not searched at all, an exact
/// code outranks a name that merely contains the term, the facility narrowing reaches through a
/// document's warehouse, and pharmacy finds an order or a patient by MRN.
/// </summary>
public class GlobalSearchTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private GlobalSearchQueryHandler Handler() => new(
        [
            new ItemSearchProvider(_fixture.DbContext),
            new StockLotSearchProvider(_fixture.DbContext),
            new PurchaseOrderSearchProvider(_fixture.DbContext),
            new GoodsReceiptSearchProvider(_fixture.DbContext),
            new SupplierSearchProvider(_fixture.DbContext),
            new MedicationSearchProvider(_fixture.DbContext),
            new PharmacyOrderSearchProvider(_fixture.DbContext, new FakeCurrentUserService()),
            new PatientMedicationProfileSearchProvider(_fixture.DbContext, new FakeCurrentUserService()),
        ],
        _currentUser);

    [Fact]
    public async Task Search_SkipsEveryKindTheCallerMayNotRead()
    {
        await SeedInventoryAsync();
        _currentUser.GrantedPermissions = ["inventory:items:read"];

        var result = await Handler().Handle(new GlobalSearchQuery("acme"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        // "acme" is in the supplier's name and the item's name; only the item may be seen.
        var group = Assert.Single(result.Value.Groups);
        Assert.Equal("item", group.Type);
        Assert.DoesNotContain(result.Value.Groups, g => g.Type == "supplier");

        _currentUser.GrantedPermissions = ["inventory:items:read", "inventory:suppliers:read"];
        var withSuppliers = await Handler().Handle(new GlobalSearchQuery("acme"), CancellationToken.None);
        Assert.Equal(["item", "supplier"], withSuppliers.Value.Groups.Select(g => g.Type).OrderBy(t => t));
    }

    [Fact]
    public async Task Search_RanksAnExactCodeAboveAPrefixAboveAContains_AndRoutesToTheRecord()
    {
        var world = await SeedInventoryAsync();

        var result = await Handler().Handle(new GlobalSearchQuery("PO-2026-0102", "inventory"), CancellationToken.None);

        var orders = result.Value.Groups.Single(g => g.Type == "purchase-order");
        Assert.Equal(["PO-2026-0102", "PO-2026-01020", "XPO-2026-0102"], orders.Hits.Select(h => h.Title));
        Assert.Equal([SearchScoring.Exact, SearchScoring.Prefix, SearchScoring.Contains], orders.Hits.Select(h => h.Score));
        Assert.Equal($"/inventory/purchase-orders/{world.ExactOrderId}", orders.Hits[0].Route);

        // The group with the exact match is first; the item found by "0102" in its barcode comes after.
        Assert.Equal("purchase-order", result.Value.Groups[0].Type);
    }

    [Fact]
    public async Task Search_IsCaseInsensitive_EscapesWildcards_AndFindsALotByNumber()
    {
        var world = await SeedInventoryAsync();

        var lots = (await Handler().Handle(new GlobalSearchQuery("lot-44"), CancellationToken.None)).Value
            .Groups.Single(g => g.Type == "lot");
        var hit = Assert.Single(lots.Hits);
        Assert.StartsWith("LOT-4471 — ITEM-1", hit.Title);
        Assert.Equal($"/inventory/items/{world.ItemId}/360?lot=LOT-4471", hit.Route);

        // A literal percent sign is a character, not "anything".
        var none = await Handler().Handle(new GlobalSearchQuery("%%"), CancellationToken.None);
        Assert.Empty(none.Value.Groups);
    }

    [Fact]
    public async Task Search_NarrowedToAFacility_HidesAnotherSitesDocuments()
    {
        var world = await SeedInventoryAsync();

        var everywhere = await Handler().Handle(new GlobalSearchQuery("GRN-", "inventory"), CancellationToken.None);
        Assert.Equal(2, everywhere.Value.Groups.Single(g => g.Type == "goods-receipt").Hits.Count);

        var scoped = await Handler().Handle(new GlobalSearchQuery("GRN-", "inventory") { FacilityId = world.FacilityA }, CancellationToken.None);
        var receipts = scoped.Value.Groups.Single(g => g.Type == "goods-receipt");
        Assert.Equal("GRN-A", Assert.Single(receipts.Hits).Title);
    }

    [Fact]
    public async Task Search_InPharmacy_FindsAnOpenOrderAndThePatientByMrn()
    {
        var world = await SeedPharmacyAsync();

        var result = await Handler().Handle(new GlobalSearchQuery(world.Mrn, "pharmacy"), CancellationToken.None);

        Assert.Equal(["patient", "pharmacy-order"], result.Value.Groups.Select(g => g.Type).OrderBy(t => t));
        var order = Assert.Single(result.Value.Groups.Single(g => g.Type == "pharmacy-order").Hits);
        Assert.Equal($"/pharmacy/queue/{world.OrderId}", order.Route);
        Assert.Contains("Amoxicillin", order.Title);
        var patient = Assert.Single(result.Value.Groups.Single(g => g.Type == "patient").Hits);
        Assert.Equal($"/pharmacy/patients/{world.PatientId}/profile", patient.Route);

        // Inventory kinds are not consulted for a pharmacy search, whatever the caller may read.
        Assert.DoesNotContain(result.Value.Groups, g => g.Type == "item");
    }

    // ---- Seeding --------------------------------------------------------------------------------

    private sealed record InventoryWorld(Guid ItemId, Guid ExactOrderId, Guid FacilityA);

    private async Task<InventoryWorld> SeedInventoryAsync()
    {
        var facilityA = Guid.NewGuid();
        var facilityB = Guid.NewGuid();
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouseA = Warehouse.Create("WH-A", "Warehouse A", facilityId: facilityA);
        var warehouseB = Warehouse.Create("WH-B", "Warehouse B", facilityId: facilityB);
        var supplier = Supplier.Create("SUP-1", "Acme Medical");
        _fixture.DbContext.AddRange(category, uom, warehouseA, warehouseB, supplier);
        await _fixture.DbContext.SaveChangesAsync();

        var item = Item.Create("ITEM-1", "Acme gloves", category.Id, uom.Id, barcode: "0102-BARCODE");
        _fixture.DbContext.Items.Add(item);
        await _fixture.DbContext.SaveChangesAsync();

        var lot = StockLot.Create(item.Id, "LOT-4471", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);

        var exact = PurchaseOrder.Create("PO-2026-0102", supplier.Id, warehouseA.Id);
        var prefix = PurchaseOrder.Create("PO-2026-01020", supplier.Id, warehouseA.Id);
        var contains = PurchaseOrder.Create("XPO-2026-0102", supplier.Id, warehouseB.Id);
        _fixture.DbContext.PurchaseOrders.AddRange(exact, prefix, contains);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.GoodsReceipts.AddRange(
            GoodsReceipt.Create(_ => "GRN-A", exact.Id, warehouseA.Id, DateTimeOffset.UtcNow),
            GoodsReceipt.Create(_ => "GRN-B", contains.Id, warehouseB.Id, DateTimeOffset.UtcNow));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new InventoryWorld(item.Id, exact.Id, facilityA);
    }

    private sealed record PharmacyWorld(Guid PatientId, string Mrn, Guid OrderId);

    private async Task<PharmacyWorld> SeedPharmacyAsync()
    {
        var catalogs = await Pharmacy.PharmacyTestData.SeedCatalogsAsync(_fixture);

        var prescriber = AppUser.Create("dr", "hash", PersonName.Create("Dee", "Doc"), ContactInfo.Create("dr@example.test"));
        _fixture.DbContext.AppUsers.Add(prescriber);
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", DateTimeOffset.UtcNow, providerId: prescriber.Id);
        _fixture.DbContext.Encounters.Add(encounter);
        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);
        await _fixture.DbContext.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin 500 mg", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), prescriber.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow, concept.Id);
        _fixture.DbContext.PharmacyOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new PharmacyWorld(patient.Id, patient.Mrn, order.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
