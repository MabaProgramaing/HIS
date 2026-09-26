using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The queue board's writes (HIS-062): a drag is the domain transition and is refused where a
/// decision is needed, and a bulk verify only signs what has nothing in it to read. The reads are in
/// <see cref="PharmacyQueueBoardReadTests"/>, against Postgres.
/// </summary>
public class PharmacyQueueBoardTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly PharmacyOptions _options = new();

    private MoveQueueOrdersCommandHandler MoveHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    [Fact]
    public async Task Move_IsRefused_WhereAColumnNeedsADecisionOrTheStateMachineSaysNo()
    {
        var world = await SeedAsync();
        var received = await AddOrderAsync(world, "Received", OrderPriority.Routine);
        var pickedUp = await AddOrderAsync(world, "Ready for pickup", OrderPriority.Routine, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow);
            o.MarkReadyForPickup(_clock.UtcNow);
        });

        var toPreparing = await MoveHandler().Handle(new MoveQueueOrdersCommand([received], QueueStage.Preparing), CancellationToken.None);
        Assert.Equal("PharmacyOrder.VerificationRequired", Assert.Single(toPreparing.Value.Outcomes).Code);

        var toDelivered = await MoveHandler().Handle(new MoveQueueOrdersCommand([received], QueueStage.Delivered), CancellationToken.None);
        Assert.Equal("PharmacyOrder.DispenseRequired", Assert.Single(toDelivered.Value.Outcomes).Code);

        var backToNew = await MoveHandler().Handle(new MoveQueueOrdersCommand([pickedUp], QueueStage.New), CancellationToken.None);
        Assert.Equal("PharmacyOrder.CannotReturnToNew", Assert.Single(backToNew.Value.Outcomes).Code);

        // The state machine's own refusal, carried through with its message rather than thrown.
        var backToVerifying = await MoveHandler().Handle(new MoveQueueOrdersCommand([pickedUp], QueueStage.Verifying), CancellationToken.None);
        var refused = Assert.Single(backToVerifying.Value.Outcomes);
        Assert.Equal("PharmacyOrder.InvalidTransition", refused.Code);
        Assert.Contains("ReadyForPickup", refused.Message);

        _fixture.DbContext.ChangeTracker.Clear();
        var untouched = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == received);
        Assert.Equal(PharmacyOrderStatus.Received, untouched.Status);
    }

    [Fact]
    public async Task Move_RunsTheDomainTransition_StampsTheStageClock_AndReportsPerOrder()
    {
        var world = await SeedAsync();
        var received = await AddOrderAsync(world, "Received", OrderPriority.Routine);
        var verified = await AddOrderAsync(world, "Verified", OrderPriority.Routine, o => o.MarkReadyForPreparation(_clock.UtcNow));
        var missing = Guid.NewGuid();

        _clock.UtcNow = _clock.UtcNow.AddMinutes(12);
        var movedAt = _clock.UtcNow;

        var result = await MoveHandler().Handle(
            new MoveQueueOrdersCommand([received, verified, missing], QueueStage.Verifying), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var outcomes = result.Value.Outcomes.ToDictionary(o => o.PharmacyOrderId);
        Assert.True(outcomes[received].Succeeded);
        Assert.Equal("PharmacyOrder.InvalidTransition", outcomes[verified].Code); // ReadyForPreparation cannot go back to review
        Assert.Equal("PharmacyOrder.NotFound", outcomes[missing].Code);
        Assert.Equal(1, result.Value.SucceededCount);
        Assert.Equal(2, result.Value.RefusedCount);

        _fixture.DbContext.ChangeTracker.Clear();
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == received);
        Assert.Equal(PharmacyOrderStatus.UnderReview, order.Status);
        Assert.Equal(movedAt, order.StatusChangedAt);

        // Ready is two statuses deep: the first drop prepares, the second marks it for pickup.
        var toReady = await MoveHandler().Handle(new MoveQueueOrdersCommand([verified], QueueStage.Ready), CancellationToken.None);
        Assert.True(Assert.Single(toReady.Value.Outcomes).Succeeded);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(PharmacyOrderStatus.Prepared, (await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == verified)).Status);

        var toReadyAgain = await MoveHandler().Handle(new MoveQueueOrdersCommand([verified], QueueStage.Ready), CancellationToken.None);
        Assert.True(Assert.Single(toReadyAgain.Value.Outcomes).Succeeded);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(PharmacyOrderStatus.ReadyForPickup, (await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == verified)).Status);
    }

    [Fact]
    public async Task Move_ToPreparing_IsAllowedOnceTheCurrentVersionIsVerified()
    {
        var world = await SeedAsync();
        var held = await AddOrderAsync(world, "Held after verification", OrderPriority.Routine, o => o.MarkUnderReview(_clock.UtcNow));
        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            held, 1, world.PharmacistId, VerificationOutcome.Verified, _clock.UtcNow));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await MoveHandler().Handle(new MoveQueueOrdersCommand([held], QueueStage.Preparing), CancellationToken.None);

        Assert.True(Assert.Single(result.Value.Outcomes).Succeeded);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, (await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == held)).Status);
    }

    [Fact]
    public async Task BulkVerify_SignsOnlyWhatHasNothingToRead_AndSendsTheRestToTheReviewScreen()
    {
        var world = await SeedAsync();
        var clean = await AddOrderAsync(world, "Plain amoxicillin", OrderPriority.Routine);
        var controlled = await AddOrderAsync(world, "Morphine", OrderPriority.Routine, conceptId: world.ControlledConceptId);
        var unmapped = await AddOrderAsync(world, "Something unmapped", OrderPriority.Routine, mapped: false);

        var handler = new BulkVerifyQueueOrdersCommandHandler(RoutingSender());
        var result = await handler.Handle(new BulkVerifyQueueOrdersCommand([clean, controlled, unmapped]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var outcomes = result.Value.Outcomes.ToDictionary(o => o.PharmacyOrderId);
        Assert.True(outcomes[clean].Succeeded);
        Assert.Equal("PharmacyVerification.ReviewRequired", outcomes[controlled].Code);
        Assert.Contains("Controlled", outcomes[controlled].Message);
        Assert.Equal("PharmacyVerification.ReviewRequired", outcomes[unmapped].Code);

        _fixture.DbContext.ChangeTracker.Clear();
        var verified = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == clean);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, verified.Status);

        var record = await _fixture.DbContext.PharmacyVerifications.AsNoTracking().SingleAsync(v => v.PharmacyOrderId == clean);
        Assert.Equal(VerificationOutcome.Verified, record.Outcome);
        Assert.Equal(BulkVerifyQueueOrdersCommandHandler.BoardNote, record.Notes);
        Assert.False(await _fixture.DbContext.PharmacyVerifications.AnyAsync(v => v.PharmacyOrderId == controlled));

        // A second pass does not sign the same version twice.
        var again = await handler.Handle(new BulkVerifyQueueOrdersCommand([clean]), CancellationToken.None);
        Assert.Equal("PharmacyVerification.ReviewRequired", Assert.Single(again.Value.Outcomes).Code);
    }

    // ---- Seeding --------------------------------------------------------------------------------

    private sealed record World(Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid ConceptId, Guid ControlledConceptId);

    private async Task<World> SeedAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        var controlled = MedicationConcept.Create(
            "MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);
        _fixture.DbContext.MedicationConcepts.AddRange(concept, controlled);

        // One active rule: an empty knowledge base is "decision support unavailable", which the bulk
        // path rightly refuses to sign past.
        _fixture.DbContext.DrugInteractionRules.Add(DrugInteractionRule.Create(
            "Anticoagulants", "NSAIDs", ClinicalAlertSeverity.Critical,
            "Markedly increased risk of gastrointestinal bleeding.", "Hospital formulary 2026",
            leftTherapeuticClassItemId: catalogs.DoseFormId, rightTherapeuticClassItemId: catalogs.RouteId));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(patient.Id, encounter.Id, pharmacist.Id, concept.Id, controlled.Id);
    }

    private async Task<Guid> AddOrderAsync(
        World world,
        string display,
        OrderPriority priority,
        Action<PharmacyOrder>? arrange = null,
        DateTimeOffset? receivedAt = null,
        decimal? requestedQuantity = null,
        Guid? conceptId = null,
        bool mapped = true)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), receivedAt ?? _clock.UtcNow,
            conceptId ?? (mapped ? world.ConceptId : null),
            priority: priority, requestedQuantity: requestedQuantity);
        arrange?.Invoke(order);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    /// <summary>Routes the two requests the bulk verify sends to their real handlers, without a pipeline.</summary>
    private ISender RoutingSender() => new HandlerRoutingSender(request => request switch
    {
        GetVerificationContextQuery q => new GetVerificationContextQueryHandler(_fixture.DbContext, _clock, Options.Create(_options))
            .Handle(q, CancellationToken.None).ContinueWith(t => (object)t.Result),
        VerifyPharmacyOrderCommand c => new VerifyPharmacyOrderCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(_options), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture))
            .Handle(c, CancellationToken.None).ContinueWith(t => (object)t.Result),
        _ => throw new NotSupportedException(request.GetType().Name),
    });

    private sealed class HandlerRoutingSender(Func<object, Task<object>> route) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            (TResponse)await route(request);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            throw new NotSupportedException();

        public async Task<object?> Send(object request, CancellationToken cancellationToken = default) => await route(request);

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    public void Dispose() => _fixture.Dispose();
}
