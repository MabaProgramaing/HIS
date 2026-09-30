using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The stock world the HIS-072 availability and worklist tests share.</summary>
internal static class PharmacyStockTestWorld
{
    public sealed record World(
        Guid ConceptId, Guid ProductId, Guid ItemId,
        Guid WarehouseA, Guid WarehouseB, Guid WarehouseC,
        Guid LocationA, Guid LocationB, Guid LocationC,
        Guid FacilityNorth, Guid FacilitySouth,
        Guid LotGood, Guid LotSoon, Guid LotPast, Guid LotRecalled,
        Guid BoxUomId, Guid TabletUomId);

    /// <summary>
    /// Two facilities: North has pharmacies A and B, South has C. One product, stocked in boxes of
    /// ten tablets, with a good lot (2027), a lot expiring in 60 days, an expired lot and a recalled one.
    /// </summary>
    public static async Task<World> BuildAsync(SqliteInMemoryFixture fixture)
    {
        var db = fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(fixture);

        var organization = Domain.Entities.Hr.Organization.Create("ORG", "GreenLand");
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        var north = Domain.Entities.Hr.Facility.Create(organization.Id, "NORTH", "North", Domain.Entities.Hr.FacilityType.Hospital);
        var south = Domain.Entities.Hr.Facility.Create(organization.Id, "SOUTH", "South", Domain.Entities.Hr.FacilityType.Hospital);
        db.Facilities.AddRange(north, south);

        var warehouseA = Warehouse.Create("PH-A", "Pharmacy A", facilityId: north.Id);
        var warehouseB = Warehouse.Create("PH-B", "Pharmacy B", facilityId: north.Id);
        var warehouseC = Warehouse.Create("PH-C", "Pharmacy C", facilityId: south.Id);
        db.Warehouses.AddRange(warehouseA, warehouseB, warehouseC);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var box = UnitOfMeasure.Create("BOX", "Box");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.AddRange(box, tablet);
        var manufacturer = Manufacturer.Create("ACME", "Acme Pharma");
        db.Manufacturers.Add(manufacturer);
        await db.SaveChangesAsync();

        var locationA = PharmacyLocation.Create("LOC-A", "Outpatient A", PharmacyServiceType.Outpatient, warehouseA.Id);
        var locationB = PharmacyLocation.Create("LOC-B", "Inpatient B", PharmacyServiceType.Inpatient, warehouseB.Id);
        var locationC = PharmacyLocation.Create("LOC-C", "Outpatient C", PharmacyServiceType.Outpatient, warehouseC.Id);
        db.PharmacyLocations.AddRange(locationA, locationB, locationC);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-BOX", "Amoxicillin 500 mg tablets (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "AMOX-A", "Amoxil", item.Id, 10m,
            packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        db.MedicationProducts.Add(product);

        var lotGood = StockLot.Create(item.Id, "LOT-GOOD", new DateOnly(2027, 6, 30), manufacturerId: manufacturer.Id);
        var lotSoon = StockLot.Create(item.Id, "LOT-SOON", new DateOnly(2026, 7, 31), manufacturerId: manufacturer.Id);
        var lotPast = StockLot.Create(item.Id, "LOT-PAST", new DateOnly(2026, 5, 1));
        var lotRecalled = StockLot.Create(item.Id, "LOT-RECALLED", new DateOnly(2027, 1, 1));
        lotRecalled.BlockForRecall();
        db.StockLots.AddRange(lotGood, lotSoon, lotPast, lotRecalled);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            concept.Id, product.Id, item.Id,
            warehouseA.Id, warehouseB.Id, warehouseC.Id,
            locationA.Id, locationB.Id, locationC.Id,
            north.Id, south.Id,
            lotGood.Id, lotSoon.Id, lotPast.Id, lotRecalled.Id,
            box.Id, tablet.Id);
    }

}
