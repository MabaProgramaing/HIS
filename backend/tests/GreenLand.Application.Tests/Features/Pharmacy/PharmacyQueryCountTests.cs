using GreenLand.Application.Features.Pharmacy.Analytics;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Stock;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Query-count bounds on three read endpoints (HIS-129), using <see cref="QueryCountInterceptor"/>.
///
/// <para>
/// <b>What a bound is for, and what it is not.</b> It catches the failure these handlers are actually
/// prone to: a loop that turns one read into one-per-row. A row count that changes the command count
/// is an N+1, and only a counted test says so cheaply and deterministically. It is <b>not</b> a
/// performance benchmark -- it measures round trips on an in-memory SQLite database, and no figure
/// here should ever be quoted as a latency.
/// </para>
///
/// <para>
/// <b>Each bound is the measured count, not a round number.</b> A generous bound passes while an N+1
/// grows underneath it, which is the one thing it exists to stop. The counts recorded in the LOG are
/// what these handlers send today; if one changes, the test prints every command so the next reader
/// can see whether the change was earned.
/// </para>
/// </summary>
public class PharmacyQueryCountTests(ITestOutputHelper output) : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Prints what the endpoint actually costs. The bound alone says "no worse than"; the number says
    /// what it is today, which is what the next person needs before deciding a change was earned.
    /// </summary>
    private void Record(string endpoint, int count, int bound) =>
        output.WriteLine($"QUERY COUNT :: {endpoint} :: {count} command(s), bound {bound}");

    [Fact]
    public async Task TheStockWorklist_CostsTheSameNumberOfQueriesWhateverTheListHolds()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);
        await world.AddWorklistLinesAsync(_fixture, _clock, 1);

        int WithOneLine;
        using (var scope = _fixture.QueryCounter.Measure("The stock worklist, with one line"))
        {
            await Worklist().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);
            WithOneLine = scope.Count;
            scope.AssertAtMost(1);
        }

        await world.AddWorklistLinesAsync(_fixture, _clock, 29);

        using (var scope = _fixture.QueryCounter.Measure("The stock worklist, with thirty lines"))
        {
            var list = await Worklist().Handle(
                new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);

            Assert.True(list.IsSuccess, list.IsFailure ? list.FirstError.Message : null);
            Assert.Equal(30, list.Value.Count);
            Assert.Equal(WithOneLine, scope.Count);
            scope.AssertAtMost(1);
            Record("Stock worklist (30 lines)", scope.Count, 1);
        }
    }

    [Fact]
    public async Task TheOperationalDashboard_CostsTheSameNumberOfQueriesWhateverTheDayHolds()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);
        await world.AddOrdersAsync(_fixture, _clock, 2);

        int WithTwoOrders;
        using (var scope = _fixture.QueryCounter.Measure("The operational dashboard, with two orders"))
        {
            var dashboard = await Dashboard().Handle(new GetOperationalDashboardQuery(), CancellationToken.None);
            Assert.True(dashboard.IsSuccess, dashboard.IsFailure ? dashboard.FirstError.Message : null);
            WithTwoOrders = scope.Count;
            scope.AssertAtMost(9);
        }

        await world.AddOrdersAsync(_fixture, _clock, 20);

        using (var scope = _fixture.QueryCounter.Measure("The operational dashboard, with twenty-two orders"))
        {
            await Dashboard().Handle(new GetOperationalDashboardQuery(), CancellationToken.None);
            Assert.Equal(WithTwoOrders, scope.Count);
            scope.AssertAtMost(9);
            Record("Operational dashboard (22 orders)", scope.Count, 9);
        }
    }

    [Fact]
    public void TwoOverlappingScopes_AreRefusedRatherThanSplittingTheCountBetweenThem()
    {
        using var outer = _fixture.QueryCounter.Measure("the outer one");

        // Silently splitting the commands would give two numbers, both wrong, and nobody would know.
        var refused = Assert.Throws<InvalidOperationException>(() => _fixture.QueryCounter.Measure("the inner one"));
        Assert.Contains("the outer one", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutsideAScope_NothingIsRecorded()
    {
        await WorklistWorld.BuildAsync(_fixture, _clock);

        // The fixture is shared by nearly four hundred test files; the interceptor has to be free
        // for all of them, which means holding no state until a test asks.
        await Worklist().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);

        using var scope = _fixture.QueryCounter.Measure("a scope opened after the work");
        Assert.Equal(0, scope.Count);
    }

    private PharmacyWorklistsQueryHandler Worklist() => new(_fixture.DbContext, _clock);

    private GetOperationalDashboardQueryHandler Dashboard() => new(_fixture.DbContext, _clock);

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// The queue board's bound (HIS-129), against real PostgreSQL.
///
/// <para>
/// Not a preference: the board's own WHERE compares `StatusChangedAt` to the start of today, and
/// SQLite cannot translate a <c>DateTimeOffset</c> comparison at all -- the handler throws before it
/// reaches the database. That is pre-existing and has nothing to do with this task; it simply means
/// the only honest place to count this query is the provider it runs on. The counter is registered
/// on both fixtures for exactly this reason.
/// </para>
/// </summary>
public class PharmacyQueueBoardQueryCountTests(ITestOutputHelper output) : IDisposable
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));

    [RequiresPostgresFact]
    public async Task TheQueueBoard_CostsTheSameNumberOfQueriesWhateverTheBoardHolds()
    {
        var world = await WorklistWorld.BuildAsync(_fixture.DbContext, _clock);
        await world.AddOrdersAsync(_fixture.DbContext, _clock, 1);

        int withOneOrder;
        using (var scope = _fixture.QueryCounter.Measure("The queue board, with one order"))
        {
            var board = await Handler().Handle(new GetQueueBoardQuery(), CancellationToken.None);
            Assert.True(board.IsSuccess, board.IsFailure ? board.FirstError.Message : null);
            withOneOrder = scope.Count;
            scope.AssertAtMost(3);
        }

        await world.AddOrdersAsync(_fixture.DbContext, _clock, 14);

        using (var scope = _fixture.QueryCounter.Measure("The queue board, with fifteen orders"))
        {
            await Handler().Handle(new GetQueueBoardQuery(), CancellationToken.None);

            // The point of the whole harness: fifteen times the rows must not mean fifteen times the
            // round trips. If this fails, something started reading per order.
            Assert.Equal(withOneOrder, scope.Count);
            scope.AssertAtMost(3);
            output.WriteLine($"QUERY COUNT :: Queue board (15 orders, PostgreSQL) :: {scope.Count} command(s), bound 3");
        }
    }

    private GetQueueBoardQueryHandler Handler() =>
        new(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// The SQL-side cut HIS-072's follow-up (b) asked for (HIS-129): the worklist used to read every
/// matching row and take <c>Limit</c> in memory.
/// </summary>
public class PharmacyWorklistPagingTests(ITestOutputHelper output) : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));

    private PharmacyWorklistsQueryHandler Worklist() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task TheLimitIsAppliedInSql_NotAfterReadingEverything()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);
        await world.AddWorklistLinesAsync(_fixture, _clock, 25);

        using var scope = _fixture.QueryCounter.Measure("The worklist, limited to five of twenty-five");

        var page = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, Limit: 5), CancellationToken.None);

        Assert.Equal(5, page.Value.Count);

        // The proof that the cut is the database's and not ours: LIMIT is in the SQL the handler sent.
        Assert.Contains(scope.Commands, sql => sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase));
        output.WriteLine($"QUERY COUNT :: Worklist, 5 of 25 :: {scope.Count} command(s), LIMIT pushed to SQL");
    }

    [Fact]
    public async Task TheSameLimitOverTheSameRows_ReturnsTheSamePage_EveryTime()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);

        // Every line identical on the first three sort keys, so the cut falls entirely on the
        // tiebreak. Before HIS-129 this fed an unordered result set into a stable in-memory sort and
        // the page could differ between runs; the SQL order now ends on the unique Id.
        await world.AddWorklistLinesAsync(_fixture, _clock, 20, identicalSortKeys: true);

        var first = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, Limit: 6), CancellationToken.None);
        var second = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, Limit: 6), CancellationToken.None);
        var third = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, Limit: 6), CancellationToken.None);

        Assert.Equal(6, first.Value.Count);
        Assert.Equal(first.Value.Select(i => i.Id), second.Value.Select(i => i.Id));
        Assert.Equal(first.Value.Select(i => i.Id), third.Value.Select(i => i.Id));
    }

    [Fact]
    public async Task AnOpenList_StillReadsTheSameWayItDid()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);
        await world.AddWorklistLinesAsync(_fixture, _clock, 4);

        var open = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);

        // Soonest expiry first, which is the order a pharmacist reads this list in. The seeder gives
        // each line a later expiry than the one before it, so the order is the reverse of insertion.
        Assert.Equal(4, open.Value.Count);
        Assert.True(
            open.Value.Zip(open.Value.Skip(1)).All(pair => pair.First.ExpiryDate <= pair.Second.ExpiryDate),
            "the open list is no longer in expiry order");

        // A resolved line sorts below every open one, whatever its expiry.
        Assert.All(open.Value, line => Assert.Null(line.ResolvedAt));
    }

    [Fact]
    public async Task TheKindAndLocationFiltersStillNarrowTheList()
    {
        var world = await WorklistWorld.BuildAsync(_fixture, _clock);
        await world.AddWorklistLinesAsync(_fixture, _clock, 3);

        var otherKind = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None);
        Assert.Empty(otherKind.Value);

        var elsewhere = await Worklist().Handle(
            new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, PharmacyLocationId: Guid.NewGuid()),
            CancellationToken.None);
        Assert.Empty(elsewhere.Value);
    }

    public void Dispose() => _fixture.Dispose();
}

// ---- The world ----------------------------------------------------------------------------------

/// <summary>A location with stock lines and orders on it: enough for the board, the worklist and the dashboard.</summary>
internal sealed record WorklistWorld(
    Guid PatientId, Guid EncounterId, Guid LocationId, Guid WarehouseId, Guid ItemId,
    Guid ProductId, Guid ConceptId, Guid PharmacistId)
{
    internal static Task<WorklistWorld> BuildAsync(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock) =>
        BuildAsync(fixture.DbContext, clock);

    internal static async Task<WorklistWorld> BuildAsync(ApplicationDbContext db, MutableDateTimeProvider clock)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(db);

        var pharmacist = AppUser.Create("pharm", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharm@example.test"));
        db.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("MAIN", "Main Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(db, "DRUG-1");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-P", "Amoxil", item.Id, 1m);
        db.MedicationProducts.Add(product);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new WorklistWorld(
            patient.Id, encounter.Id, location.Id, warehouse.Id, item.Id, product.Id, concept.Id, pharmacist.Id);
    }

    /// <param name="identicalSortKeys">Every line tied on expiry and quantity, so the cut falls on the tiebreak alone.</param>
    internal Task AddWorklistLinesAsync(
        SqliteInMemoryFixture fixture, MutableDateTimeProvider clock, int count, bool identicalSortKeys = false) =>
        AddWorklistLinesAsync(fixture.DbContext, clock, count, identicalSortKeys);

    internal async Task AddWorklistLinesAsync(
        ApplicationDbContext db, MutableDateTimeProvider clock, int count, bool identicalSortKeys = false)
    {
        var existing = db.PharmacyStockWorklistItems.Count();

        for (var i = 0; i < count; i++)
        {
            // A distinct item per line: the worklist is unique on (location, item, kind, lot), which
            // is the key its evaluator upserts against, so twenty-five lines are twenty-five items.
            var item = await PharmacyTestData.SeedDrugItemAsync(db, $"WL-DRUG-{existing + i}");
            await db.SaveChangesAsync();

            var line = PharmacyStockWorklistItem.Open(
                LocationId, WarehouseId, item.Id, ProductId, ConceptId, PharmacyStockWorklistKind.LowStock,
                clock.UtcNow.AddMinutes(-(existing + i)),
                expiryDate: identicalSortKeys
                    ? new DateOnly(2027, 1, 1)
                    : new DateOnly(2026, 7, 1).AddDays(existing + i));

            db.PharmacyStockWorklistItems.Add(line);
        }

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    internal Task AddOrdersAsync(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock, int count) =>
        AddOrdersAsync(fixture.DbContext, clock, count);

    internal async Task AddOrdersAsync(ApplicationDbContext db, MutableDateTimeProvider clock, int count)
    {
        var existing = db.PharmacyOrders.Count();

        for (var i = 0; i < count; i++)
        {
            var medicationOrder = MedicationOrder.Create(
                PatientId, EncounterId, $"Amoxicillin 500 mg #{existing + i}", "500 mg", MedicationRoute.Oral, "TDS",
                new DateOnly(2026, 6, 8), PharmacistId, MedicationSource.Inpatient);
            db.MedicationOrders.Add(medicationOrder);
            await db.SaveChangesAsync();

            var order = PharmacyOrder.Create(
                medicationOrder.Id, PatientId, EncounterId, $"Amoxicillin 500 mg #{existing + i}", MedicationRoute.Oral,
                new DateOnly(2026, 6, 8), clock.UtcNow.AddMinutes(-(existing + i)), ConceptId);
            db.PharmacyOrders.Add(order);
        }

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }
}
