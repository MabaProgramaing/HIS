using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The queue board's reads (HIS-062): five columns read off the order status, counts that are true
/// past the card limit and grouped in SQL, a stage clock judged against the priority's SLA, and a
/// facility narrowing that keeps the unrouted. Against Postgres, because "Delivered today" compares
/// a timestamp in SQL, which the SQLite provider the other tests use cannot translate -- and Postgres
/// is the provider the translation has to hold for. The SQL is printed so a slide back to client
/// evaluation is visible in the output.
/// </summary>
public class PharmacyQueueBoardReadTests(ITestOutputHelper output) : IDisposable
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly PharmacyOptions _options = new();

    private GetQueueBoardQueryHandler BoardHandler() => new(_fixture.DbContext, _clock, Options.Create(_options));

    [RequiresPostgresFact]
    public void BoardCounts_AreOneGroupedQuery_AndTheFacilityScopeIsASubquery()
    {
        var facilityId = Guid.NewGuid();
        var scoped = QueueBoardReader.Scope(
            _fixture.DbContext,
            new GetQueueBoardQuery(Search: "amox") { FacilityId = facilityId },
            new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

        var sql = QueueBoardReader.CountsByStatusQuery(scoped).ToQueryString();
        output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("count(*)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"Status\"", sql);
        Assert.Contains("\"FacilityId\"", sql);
        Assert.Contains("\"StatusChangedAt\"", sql);
        Assert.Contains("\"Mrn\"", sql);
    }

    [RequiresPostgresFact]
    public async Task Board_ReadsEachStatusIntoItsColumn_AndCountsPastTheCardLimit()
    {
        var world = await SeedAsync();

        var received = await AddOrderAsync(world, "New one", OrderPriority.Routine);
        var underReview = await AddOrderAsync(world, "Reviewing", OrderPriority.Routine, o => o.MarkUnderReview(_clock.UtcNow));
        var onHold = await AddOrderAsync(world, "Held", OrderPriority.Routine, o => o.MarkOnHold(_clock.UtcNow));
        var ready = await AddOrderAsync(world, "Verified", OrderPriority.Stat, o => o.MarkReadyForPreparation(_clock.UtcNow));
        var prepared = await AddOrderAsync(world, "Prepared", OrderPriority.Routine, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow);
            o.MarkPrepared(_clock.UtcNow);
        });
        await AddOrderAsync(world, "Dispensed today", OrderPriority.Routine, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow);
            o.RecordDispensed(10m, _clock.UtcNow);
        }, requestedQuantity: 10m);
        await AddOrderAsync(world, "Dispensed yesterday", OrderPriority.Routine, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow.AddDays(-1));
            o.RecordDispensed(10m, _clock.UtcNow.AddDays(-1));
        }, requestedQuantity: 10m);
        await AddOrderAsync(world, "Rejected", OrderPriority.Routine, o => o.MarkRejected(_clock.UtcNow));

        var result = await BoardHandler().Handle(new GetQueueBoardQuery(CardsPerStage: 1), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var board = result.Value;

        Assert.Equal(QueueStages.Ordered.Append(QueueStage.Stat), board.Stages.Select(s => s.Stage));

        var byStage = board.Stages.ToDictionary(s => s.Stage);
        Assert.Equal(1, byStage[QueueStage.New].Count);
        Assert.Equal(1, byStage[QueueStage.Verifying].Count);
        Assert.Equal(1, byStage[QueueStage.Preparing].Count);
        Assert.Equal(1, byStage[QueueStage.Ready].Count);
        Assert.Equal(1, byStage[QueueStage.Delivered].Count); // yesterday's is off the board; rejected never on it

        // A held order has its own lane since HIS-082; it is no longer counted as work in progress.
        Assert.Equal(1, byStage[QueueStage.Held].Count);
        Assert.Equal(onHold, Assert.Single(byStage[QueueStage.Held].Cards).Id);

        Assert.Equal(received, Assert.Single(byStage[QueueStage.New].Cards).Id);
        Assert.Equal(ready, Assert.Single(byStage[QueueStage.Preparing].Cards).Id);
        Assert.Equal(prepared, Assert.Single(byStage[QueueStage.Ready].Cards).Id);
        Assert.Equal(underReview, Assert.Single(byStage[QueueStage.Verifying].Cards).Id);

        // The SLA matrix is the one the cards were judged against.
        Assert.Equal(5, board.Sla.Single(s => s.Priority == OrderPriority.Stat && s.Stage == QueueStage.New).Minutes);
        Assert.Null(board.Sla.Single(s => s.Priority == OrderPriority.Stat && s.Stage == QueueStage.Delivered).Minutes);
    }

    [RequiresPostgresFact]
    public async Task Board_GivesModifiedHeldAndDiscontinuedPharmacyOrdersTheirOwnLanes()
    {
        // Spec §12 asks for these three queues by name (HIS-082). Modified and New share a status and
        // are told apart by the version, which is why the count is grouped on both.
        var world = await SeedAsync();

        var plain = await AddOrderAsync(world, "Plain", OrderPriority.Routine);
        var firstVersion = await AddOrderAsync(world, "Amended", OrderPriority.Routine);
        var held = await AddOrderAsync(world, "Held", OrderPriority.Routine, o => o.HoldForPrescriber(_clock.UtcNow));
        var stopped = await AddOrderAsync(world, "Stopped", OrderPriority.Routine, o => o.Discontinue(_clock.UtcNow, "Course finished"));

        var previous = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == firstVersion);
        var amended = previous.Amend(
            _clock.UtcNow, "Amended 250 mg", MedicationRoute.IV, previous.StartDate, previous.MedicationConceptId,
            previous.DoseDisplay, previous.DoseValue, previous.DoseUnitItemId, previous.FrequencyDisplay,
            previous.EndDate, previous.Priority, previous.Instructions);
        _fixture.DbContext.PharmacyOrders.Add(amended);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var board = (await BoardHandler().Handle(new GetQueueBoardQuery(), CancellationToken.None)).Value;
        var byStage = board.Stages.ToDictionary(s => s.Stage);

        Assert.Equal(1, byStage[QueueStage.New].Count);
        Assert.Equal(plain, Assert.Single(byStage[QueueStage.New].Cards).Id);

        Assert.Equal(1, byStage[QueueStage.Modified].Count);
        var modified = Assert.Single(byStage[QueueStage.Modified].Cards);
        Assert.Equal(amended.Id, modified.Id);
        Assert.Equal(2, modified.OrderVersion);

        // The diff is on the card: a pharmacist sees what moved, not only that something did.
        Assert.NotNull(modified.Amendment);
        Assert.True(modified.Amendment!.MedicationChanged);
        Assert.True(modified.Amendment.RouteChanged);
        Assert.False(modified.Amendment.FrequencyChanged);
        Assert.Equal(MedicationRoute.Oral, modified.Amendment.PreviousRoute);

        Assert.Equal(held, Assert.Single(byStage[QueueStage.Held].Cards).Id);

        var discontinued = Assert.Single(byStage[QueueStage.Discontinued].Cards);
        Assert.Equal(stopped, discontinued.Id);
        Assert.Equal("Course finished", discontinued.AmendmentReason);

        // A superseded version is history: it is on nobody's board.
        Assert.DoesNotContain(board.Stages.SelectMany(s => s.Cards), c => c.Id == firstVersion);
    }

    [RequiresPostgresFact]
    public async Task Board_JudgesTheStageClockAgainstThePrioritySla_AndPutsStatFirst()
    {
        var world = await SeedAsync();
        var arrived = _clock.UtcNow;

        var routine = await AddOrderAsync(world, "Routine, 6 min", OrderPriority.Routine, receivedAt: arrived);
        var stat = await AddOrderAsync(world, "Stat, 6 min", OrderPriority.Stat, receivedAt: arrived);

        _clock.UtcNow = arrived.AddMinutes(6);

        var board = (await BoardHandler().Handle(new GetQueueBoardQuery(), CancellationToken.None)).Value;
        var column = board.Stages.Single(s => s.Stage == QueueStage.New);

        Assert.Equal([stat, routine], column.Cards.Select(c => c.Id));
        Assert.Equal(1, column.BreachedCount);

        var statCard = column.Cards[0];
        Assert.Equal(6, statCard.StageMinutes);
        Assert.Equal(6, statCard.AgeMinutes);
        Assert.Equal(5, statCard.SlaMinutes);
        Assert.True(statCard.IsSlaBreached);

        var routineCard = column.Cards[1];
        Assert.Equal(60, routineCard.SlaMinutes);
        Assert.False(routineCard.IsSlaBreached);
    }

    [RequiresPostgresFact]
    public async Task Board_NarrowedToAFacility_KeepsItsOwnLocationsAndTheUnrouted()
    {
        var world = await SeedAsync();
        var facilityA = Guid.NewGuid();
        var facilityB = Guid.NewGuid();
        var locationA = await AddLocationAsync("PH-A", facilityA);
        var locationB = await AddLocationAsync("PH-B", facilityB);

        var atA = await AddOrderAsync(world, "At A", OrderPriority.Routine, o => o.AssignToLocation(locationA));
        await AddOrderAsync(world, "At B", OrderPriority.Routine, o => o.AssignToLocation(locationB));
        var unrouted = await AddOrderAsync(world, "Unrouted", OrderPriority.Routine);

        var board = (await BoardHandler().Handle(new GetQueueBoardQuery { FacilityId = facilityA }, CancellationToken.None)).Value;
        var column = board.Stages.Single(s => s.Stage == QueueStage.New);

        Assert.Equal(2, column.Count);
        Assert.Equal(new[] { atA, unrouted }.OrderBy(x => x), column.Cards.Select(c => c.Id).OrderBy(x => x));
    }

    // ---- Seeding --------------------------------------------------------------------------------

    /// <summary>
    /// The STAT lane (spec §14; HIS-091): every open STAT order, whatever column it is in. A lane
    /// rather than a step, because a STAT order is also in New or Verifying and the point is that
    /// nobody has to scan five columns to find the one that cannot wait.
    /// </summary>
    [RequiresPostgresFact]
    public async Task StatLane_GathersOpenStatOrders_FromEveryStage_AndLeavesTheFinishedOnesOut()
    {
        var world = await SeedAsync();

        var statNew = await AddOrderAsync(world, "STAT new", OrderPriority.Stat);
        var statPreparing = await AddOrderAsync(world, "STAT verified", OrderPriority.Stat, o => o.MarkReadyForPreparation(_clock.UtcNow));
        await AddOrderAsync(world, "Routine new", OrderPriority.Routine);
        await AddOrderAsync(world, "STAT delivered", OrderPriority.Stat, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow);
            o.RecordDispensed(10m, _clock.UtcNow);
        }, requestedQuantity: 10m);

        var result = await BoardHandler().Handle(new GetQueueBoardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);

        var lane = result.Value.Stages.Single(s => s.Stage == QueueStage.Stat);

        // Two open STAT orders from two different stages; the delivered one is finished with and the
        // routine one was never the lane's business.
        Assert.Equal(2, lane.Count);
        Assert.Equal([statNew, statPreparing], lane.Cards.Select(c => c.Id).Order());
        Assert.All(lane.Cards, c => Assert.Equal(OrderPriority.Stat, c.Priority));

        // The pipeline columns are unchanged: the same cards are still where they were. A verified
        // order sits in Preparing -- Ready is the one that has been prepared.
        var byStage = result.Value.Stages.ToDictionary(s => s.Stage);
        Assert.Equal(2, byStage[QueueStage.New].Count);
        Assert.Equal(1, byStage[QueueStage.Preparing].Count);
    }

    private sealed record World(Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid ConceptId);

    private async Task<World> SeedAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(patient.Id, encounter.Id, pharmacist.Id, concept.Id);
    }

    private async Task<Guid> AddLocationAsync(string code, Guid facilityId)
    {
        var warehouse = Warehouse.Create($"WH-{code}", $"Warehouse {code}", facilityId: facilityId);
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(code, $"Pharmacy {code}", PharmacyServiceType.Central, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return location.Id;
    }

    private async Task<Guid> AddOrderAsync(
        World world,
        string display,
        OrderPriority priority,
        Action<PharmacyOrder>? arrange = null,
        DateTimeOffset? receivedAt = null,
        decimal? requestedQuantity = null)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), receivedAt ?? _clock.UtcNow, world.ConceptId,
            priority: priority, requestedQuantity: requestedQuantity);
        arrange?.Invoke(order);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
