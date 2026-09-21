using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Pharmacy;

public class PharmacyQueueTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private GetPharmacyQueueQueryHandler Handler() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task Queue_PutsStatFirstThenUrgentThenRoutine()
    {
        // Priority is persisted as its name, so an ORDER BY on the column would sort alphabetically
        // and put Urgent ahead of STAT. This is the regression guard for that.
        var context = await SeedAsync();

        await AddOrderAsync(context, "Routine med", OrderPriority.Routine, receivedAt: _clock.UtcNow);
        await AddOrderAsync(context, "Urgent med", OrderPriority.Urgent, receivedAt: _clock.UtcNow.AddMinutes(1));
        await AddOrderAsync(context, "Stat med", OrderPriority.Stat, receivedAt: _clock.UtcNow.AddMinutes(2));

        var result = await Handler().Handle(new GetPharmacyQueueQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Stat med", "Urgent med", "Routine med"],
            result.Value.Select(o => o.MedicationDisplay));
    }

    [Fact]
    public async Task Queue_WithinAPriorityTier_PutsOldestFirst()
    {
        var context = await SeedAsync();

        await AddOrderAsync(context, "Newer", OrderPriority.Routine, receivedAt: _clock.UtcNow.AddHours(2));
        await AddOrderAsync(context, "Older", OrderPriority.Routine, receivedAt: _clock.UtcNow);

        var result = await Handler().Handle(new GetPharmacyQueueQuery(), CancellationToken.None);

        Assert.Equal(["Older", "Newer"], result.Value.Select(o => o.MedicationDisplay));
    }

    [Fact]
    public async Task Queue_ExcludesDispensedAndCancelledOrdersByDefault()
    {
        var context = await SeedAsync();

        var open = await AddOrderAsync(context, "Open", OrderPriority.Routine, _clock.UtcNow);
        var cancelled = await AddOrderAsync(context, "Cancelled", OrderPriority.Routine, _clock.UtcNow);

        var order = await _fixture.DbContext.PharmacyOrders.FindAsync(cancelled);
        order!.Cancel(DateTimeOffset.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new GetPharmacyQueueQuery(), CancellationToken.None);

        Assert.Equal(open, Assert.Single(result.Value).Id);
    }

    [Fact]
    public async Task Queue_AwaitingVerificationOnly_ExcludesAnOrderVerifiedAtItsCurrentVersion()
    {
        var context = await SeedAsync();
        var verified = await AddOrderAsync(context, "Verified", OrderPriority.Routine, _clock.UtcNow);
        await AddOrderAsync(context, "Unverified", OrderPriority.Routine, _clock.UtcNow);

        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            verified, 1, context.PharmacistId, VerificationOutcome.Verified, _clock.UtcNow));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(
            new GetPharmacyQueueQuery(AwaitingVerificationOnly: true), CancellationToken.None);

        Assert.Equal("Unverified", Assert.Single(result.Value).MedicationDisplay);
    }

    [Fact]
    public async Task Queue_MarksAnOrderVerifiedOnlyForItsCurrentVersion()
    {
        // The whole point of versioning: an amendment invalidates the earlier review.
        var context = await SeedAsync();
        var orderId = await AddOrderAsync(context, "Amended", OrderPriority.Routine, _clock.UtcNow);

        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            orderId, 1, context.PharmacistId, VerificationOutcome.Verified, _clock.UtcNow));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var beforeAmendment = await Handler().Handle(new GetPharmacyQueueQuery(), CancellationToken.None);
        Assert.True(Assert.Single(beforeAmendment.Value).IsVerifiedForCurrentVersion);

        var order = await _fixture.DbContext.PharmacyOrders.FindAsync(orderId);
        var amended = order!.Amend(
            DateTimeOffset.UtcNow,
            "Amended 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1), order.MedicationConceptId,
            "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);
        _fixture.DbContext.PharmacyOrders.Add(amended);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The queue shows the new version, not the frozen one, and it is unverified.
        var afterAmendment = await Handler().Handle(new GetPharmacyQueueQuery(), CancellationToken.None);
        var card = Assert.Single(afterAmendment.Value);
        Assert.Equal(amended.Id, card.Id);
        Assert.Equal(2, card.OrderVersion);
        Assert.False(card.IsVerifiedForCurrentVersion);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record QueueContext(Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid ConceptId);

    private async Task<QueueContext> SeedAsync()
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

        return new QueueContext(patient.Id, encounter.Id, pharmacist.Id, concept.Id);
    }

    private async Task<Guid> AddOrderAsync(
        QueueContext context, string display, OrderPriority priority, DateTimeOffset receivedAt)
    {
        var medicationOrder = MedicationOrder.Create(
            context.PatientId, context.EncounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), context.PharmacistId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, context.PatientId, context.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), receivedAt, context.ConceptId);
        order.SetPriority(priority);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
