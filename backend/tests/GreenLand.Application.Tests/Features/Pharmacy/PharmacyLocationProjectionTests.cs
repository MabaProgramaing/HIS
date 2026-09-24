using GreenLand.Application.Features.Pharmacy.Locations;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The pharmacy-locations projection actually runs (HIS-214).
///
/// <para>
/// <b>What was broken.</b> <c>PharmacyLocationProjection.Project</c> is shared by both
/// <c>ListPharmacyLocationsQueryHandler</c> and <c>GetPharmacyLocationQueryHandler</c>, and both are
/// reachable from <c>PharmacyLocationsController</c>. Neither translated, so <b>both endpoints returned
/// a 500 rather than data</b>. Nothing under <c>tests/</c> had ever executed either one, which is the
/// only reason it survived: the defect is invisible to a build and to every test that reads the entity
/// back instead of going through the query.
/// </para>
///
/// <para>
/// <b>What the failure actually was</b> -- not what the original report guessed. The projection builds a
/// <b>positional record</b>, and a positional constructor compiles to a <c>NewExpression</c> whose
/// <c>Members</c> collection is null; an anonymous type's is not. EF therefore cannot bind a member
/// access on the projected row back to a column, so the handlers' own
/// <c>OrderBy(l =&gt; l.FulfillmentPriority)</c> and <c>FirstOrDefault(l =&gt; l.Id == id)</c> -- applied
/// to the <i>result</i> of the projection -- failed to translate and took the whole query down with
/// them. The <c>(object)</c>-boxed warehouse join quoted in the report is EF's rendering of the
/// expression tree inside the message, not the cause: the join, the two <c>DefaultIfEmpty</c> left joins
/// and the owned <c>PersonName</c> read across one of them all translate perfectly well on their own,
/// and <see cref="TheProjectionShapeItselfWasNeverTheProblem"/> is the isolated proof -- a plain
/// single-table select into a positional record fails the same way with no join in sight.
/// </para>
/// </summary>
public class PharmacyLocationProjectionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _warehouseId;
    private readonly Guid _storageId;
    private readonly Guid _pharmacistId;

    public PharmacyLocationProjectionTests()
    {
        var db = _fixture.DbContext;

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store", arabicName: "المستودع الرئيسي");
        db.Warehouses.Add(warehouse);
        db.SaveChanges();

        var storage = WarehouseLocation.Create(warehouse.Id, "A-01", "Aisle A Shelf 1");
        var pharmacist = AppUser.Create(
            "pharm", "hash", PersonName.Create("Nadia", "Haddad"), ContactInfo.Create("nadia@example.test"));
        db.WarehouseLocations.Add(storage);
        db.AppUsers.Add(pharmacist);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _warehouseId = warehouse.Id;
        _storageId = storage.Id;
        _pharmacistId = pharmacist.Id;
    }

    private ListPharmacyLocationsQueryHandler ListHandler() => new(_fixture.DbContext);

    private GetPharmacyLocationQueryHandler GetHandler() => new(_fixture.DbContext);

    private Guid Seed(
        string code,
        Guid? storageId = null,
        Guid? pharmacistId = null,
        int priority = 100,
        PharmacyServiceType serviceType = PharmacyServiceType.Outpatient,
        bool active = true,
        string? nameEn = null,
        string? nameAr = null)
    {
        var location = PharmacyLocation.Create(
            code, nameEn ?? code + " pharmacy", serviceType, _warehouseId,
            nameAr: nameAr, warehouseLocationId: storageId, responsiblePharmacistUserId: pharmacistId,
            fulfillmentPriority: priority);

        if (!active)
            location.Deactivate();

        _fixture.DbContext.PharmacyLocations.Add(location);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return location.Id;
    }

    private async Task<IReadOnlyList<PharmacyLocationDto>> ListAsync(ListPharmacyLocationsQuery? query = null)
    {
        var result = await ListHandler().Handle(query ?? new ListPharmacyLocationsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        return result.Value;
    }

    // ---- (a) and (b): both handlers execute, end to end ---------------------------------------------

    [Fact]
    public async Task TheListQuery_Executes_AndTheRowCarriesEveryJoinedLabel()
    {
        var id = Seed("MAIN", _storageId, _pharmacistId);

        var row = Assert.Single(await ListAsync());

        Assert.Equal(id, row.Id);
        Assert.Equal(_warehouseId, row.WarehouseId);
        Assert.Equal("PH-MAIN", row.WarehouseCode);
        Assert.Equal("Main Pharmacy Store", row.WarehouseName);
        Assert.Equal("المستودع الرئيسي", row.WarehouseArabicName);
        Assert.Equal(_storageId, row.WarehouseLocationId);
        Assert.Equal("Aisle A Shelf 1", row.WarehouseLocationName);
        Assert.Equal(_pharmacistId, row.ResponsiblePharmacistUserId);
        Assert.Equal("Nadia Haddad", row.ResponsiblePharmacistName);
    }

    [Fact]
    public async Task TheDetailQuery_Executes_AndSharesTheSameLabels()
    {
        // The detail screen was not in the original report, and it is the same projection, so it was
        // down for exactly the same reason.
        var id = Seed("MAIN", _storageId, _pharmacistId);

        var result = await GetHandler().Handle(new GetPharmacyLocationQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal("PH-MAIN", result.Value.WarehouseCode);
        Assert.Equal("Aisle A Shelf 1", result.Value.WarehouseLocationName);
        Assert.Equal("Nadia Haddad", result.Value.ResponsiblePharmacistName);
    }

    [Fact]
    public async Task TheDetailQuery_StillSaysNotFound_ForAnIdThatIsNotThere()
    {
        // The id predicate moved from the projected row onto the entity; this is the assertion that it
        // is still a predicate, and not a no-op that hands back the first location it finds.
        Seed("MAIN");

        var result = await GetHandler().Handle(new GetPharmacyLocationQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PharmacyLocation.NotFound", result.FirstError.Code);
    }

    // ---- (d) the left joins still behave -------------------------------------------------------------

    [Fact]
    public async Task ALocationWithNoStorageAndNoPharmacist_ComesBackWithNullsRatherThanDisappearing()
    {
        // The distinction a LEFT JOIN exists for. An inner join here would drop most of the estate's
        // locations out of the list entirely, which is a worse failure than the one being fixed because
        // it looks like success.
        var bare = Seed("SAT", storageId: null, pharmacistId: null);
        var full = Seed("MAIN", _storageId, _pharmacistId, priority: 50);

        var rows = await ListAsync();

        Assert.Equal(2, rows.Count);

        var row = Assert.Single(rows, r => r.Id == bare);

        Assert.Null(row.WarehouseLocationId);
        Assert.Null(row.WarehouseLocationName);
        Assert.Null(row.ResponsiblePharmacistUserId);
        Assert.Null(row.ResponsiblePharmacistName);

        // And the warehouse join is still an inner one, so the row that has everything is unaffected.
        Assert.Equal("Aisle A Shelf 1", Assert.Single(rows, r => r.Id == full).WarehouseLocationName);
    }

    // ---- the filters and the ordering, which are what moved ------------------------------------------

    [Fact]
    public async Task TheListComesBackInFulfillmentPriorityThenNameOrder()
    {
        // The ordering moved from the projected row onto the entity, so it is worth asserting that it
        // survived the move rather than being dropped on the floor by the joins that follow it.
        var third = Seed("C", priority: 200, nameEn: "Chemo satellite");
        var first = Seed("A", priority: 10, nameEn: "Central outpatient");
        var second = Seed("B", priority: 100, nameEn: "A-block inpatient");
        var fourth = Seed("D", priority: 100, nameEn: "Z-block inpatient");

        var rows = await ListAsync();

        Assert.Equal(new[] { first, second, fourth, third }, rows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task TheServiceTypeAndActiveFilters_StillNarrowTheList()
    {
        var outpatient = Seed("OUT", serviceType: PharmacyServiceType.Outpatient);
        Seed("INP", serviceType: PharmacyServiceType.Inpatient);
        Seed("OLD", serviceType: PharmacyServiceType.Outpatient, active: false);

        var rows = await ListAsync(new ListPharmacyLocationsQuery(
            ServiceType: PharmacyServiceType.Outpatient, IsActive: true));

        Assert.Equal(outpatient, Assert.Single(rows).Id);
    }

    [Fact]
    public async Task TheSearchTerm_StillMatchesCodeEnglishNameAndArabicName()
    {
        var byCode = Seed("ONCO", nameEn: "Tower pharmacy");
        var byEnglish = Seed("T2", nameEn: "Chemotherapy day unit");
        var byArabic = Seed("T3", nameEn: "Third floor", nameAr: "صيدلية الأورام");
        Seed("T4", nameEn: "Emergency pharmacy");

        Assert.Equal(byCode, Assert.Single(await ListAsync(new ListPharmacyLocationsQuery(Search: "onco"))).Id);
        Assert.Equal(byEnglish, Assert.Single(await ListAsync(new ListPharmacyLocationsQuery(Search: "chemotherapy day"))).Id);
        Assert.Equal(byArabic, Assert.Single(await ListAsync(new ListPharmacyLocationsQuery(Search: "الأورام"))).Id);
        Assert.Empty(await ListAsync(new ListPharmacyLocationsQuery(Search: "cardiology")));
    }

    // ---- (c) one query, not a fan-out ----------------------------------------------------------------

    [Fact]
    public async Task TheLabelsStillArriveInOneQuery_NoMatterHowManyRows()
    {
        // The projection's doc comment states why it is a single multi-join expression: "so a screen
        // never has to fan out per row to name the warehouse it points at". A fix that replaced the
        // joins with per-row lookups would have traded a broken screen for a slow one, so the bound is
        // asserted at one row and at twenty -- a count that moves with the row count IS the fan-out.
        Seed("MAIN", _storageId, _pharmacistId);

        using (var scope = _fixture.QueryCounter.Measure("The pharmacy-locations list, with one row"))
        {
            Assert.Single(await ListAsync());
            scope.AssertAtMost(1);
        }

        for (var i = 0; i < 19; i++)
            Seed("SAT" + i.ToString("D2"), _storageId, _pharmacistId, priority: 100 + i);

        using (var scope = _fixture.QueryCounter.Measure("The pharmacy-locations list, with twenty rows"))
        {
            Assert.Equal(20, (await ListAsync()).Count);
            scope.AssertAtMost(1);
        }
    }

    [Fact]
    public async Task TheDetailScreenAlsoTakesOneQuery()
    {
        var id = Seed("MAIN", _storageId, _pharmacistId);

        using var scope = _fixture.QueryCounter.Measure("The pharmacy-location detail screen");

        var result = await GetHandler().Handle(new GetPharmacyLocationQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        scope.AssertAtMost(1);
    }

    // ---- (e) the cause, isolated ---------------------------------------------------------------------

    [Fact]
    public async Task TheProjectionShapeItselfWasNeverTheProblem()
    {
        // The report blamed the warehouse join. This is the isolated counter-example: ONE table, NO
        // join, NO DefaultIfEmpty, NO owned type -- just a positional record and a member access on the
        // projected row -- and it fails identically. What EF cannot do is bind that member access back
        // to a column, because a positional constructor carries no member map.
        //
        // Kept as an executable statement of the cause rather than a comment: if a later EF version
        // learns the pushdown, this test fails and says so, and the workaround in the two handlers can
        // be reconsidered instead of being cargo-culted into the next projection.
        var projected = _fixture.DbContext.Warehouses
            .Select(w => new PharmacyWarehouseDto(w.Id, w.Code, w.Name, w.ArabicName));

        // Unordered, the very same projection translates perfectly well.
        Assert.Single(await projected.ToListAsync());

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => projected.OrderBy(w => w.Code).ToListAsync());

        Assert.Contains("could not be translated", thrown.Message);
    }

    public void Dispose() => _fixture.Dispose();
}
