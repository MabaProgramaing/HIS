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

        Assert.Equal(QueueStages.Ordered, board.Stages.Select(s => s.Stage));

        var byStage = board.Stages.ToDictionary(s => s.Stage);
        Assert.Equal(1, byStage[QueueStage.New].Count);
        Assert.Equal(2, byStage[QueueStage.Verifying].Count);
        Assert.Equal(1, byStage[QueueStage.Preparing].Count);
        Assert.Equal(1, byStage[QueueStage.Ready].Count);
        Assert.Equal(1, byStage[QueueStage.Delivered].Count); // yesterday's is off the board; rejected never on it

        // One card per column was asked for; the count still says two are verifying.
        Assert.Single(byStage[QueueStage.Verifying].Cards);
        Assert.Equal(received, Assert.Single(byStage[QueueStage.New].Cards).Id);
        Assert.Equal(ready, Assert.Single(byStage[QueueStage.Preparing].Cards).Id);
        Assert.Equal(prepared, Assert.Single(byStage[QueueStage.Ready].Cards).Id);
        Assert.Contains(Assert.Single(byStage[QueueStage.Verifying].Cards).Id, new[] { underReview, onHold });

        // The SLA matrix is the one the cards were judged against.
        Assert.Equal(5, board.Sla.Single(s => s.Priority == OrderPriority.Stat && s.Stage == QueueStage.New).Minutes);
        Assert.Null(board.Sla.Single(s => s.Priority == OrderPriority.Stat && s.Stage == QueueStage.Delivered).Minutes);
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
