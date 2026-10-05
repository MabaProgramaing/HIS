using GreenLand.Application.Features.Pharmacy.Governance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The break-glass rules on their own (spec §47; HIS-099).</summary>
public class BreakGlassRuleTests
{
    [Fact]
    public void APatientWithAPharmacyOrderIsNotBreakGlass()
    {
        // The rule is a working relationship, not a facility boundary: a pharmacist covering another
        // site at night is doing their job.
        Assert.False(BreakGlassRules.RequiresBreakGlass(patientHasPharmacyOrder: true));
        Assert.True(BreakGlassRules.RequiresBreakGlass(patientHasPharmacyOrder: false));
    }

    [Fact]
    public void AReasonHasToSaySomething()
    {
        Assert.Throws<ArgumentException>(() => PharmacyBreakGlassAccess.Open(
            Guid.NewGuid(), Guid.NewGuid(), "x", DateTimeOffset.UtcNow));

        Assert.Throws<ArgumentException>(() => PharmacyBreakGlassAccess.Open(
            Guid.NewGuid(), Guid.NewGuid(), "   ", DateTimeOffset.UtcNow));

        var opened = PharmacyBreakGlassAccess.Open(
            Guid.NewGuid(), Guid.NewGuid(), "Ward rang about an interaction on a patient not yet ordered for.",
            DateTimeOffset.UtcNow);

        Assert.True(opened.NeedsReview);
    }

    [Fact]
    public void ItExpires_BecauseABreakGlassThatDoesNotIsAPermission()
    {
        var opened = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

        var access = PharmacyBreakGlassAccess.Open(
            Guid.NewGuid(), Guid.NewGuid(), "Ward rang about an interaction.", opened, windowMinutes: 60);

        Assert.True(access.IsOpenAt(opened));
        Assert.True(access.IsOpenAt(opened.AddMinutes(59)));
        Assert.False(access.IsOpenAt(opened.AddMinutes(60)));
        Assert.False(access.IsOpenAt(opened.AddMinutes(-1)));
    }

    [Fact]
    public void NobodyReviewsTheirOwnBreakGlass()
    {
        var reader = Guid.NewGuid();

        var access = PharmacyBreakGlassAccess.Open(
            reader, Guid.NewGuid(), "Ward rang about an interaction.", DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            access.Review(BreakGlassReviewOutcome.Appropriate, reader, DateTimeOffset.UtcNow));

        // And a verdict that needs acting on needs words somebody can act on.
        Assert.Throws<ArgumentException>(() =>
            access.Review(BreakGlassReviewOutcome.Inappropriate, Guid.NewGuid(), DateTimeOffset.UtcNow));

        access.Review(
            BreakGlassReviewOutcome.Inappropriate, Guid.NewGuid(), DateTimeOffset.UtcNow, "No clinical reason given.");

        Assert.False(access.NeedsReview);

        Assert.Throws<InvalidOperationException>(() =>
            access.Review(BreakGlassReviewOutcome.Appropriate, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}

/// <summary>Break-glass against real records (spec §47; HIS-099).</summary>
public class PharmacyBreakGlassTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task APatientWithNoPharmacyOrder_NeedsTheGlassBroken_AndThenOpens()
    {
        var world = await BuildAsync();

        var refused = await BreakGlassGate.CheckAsync(
            _fixture.DbContext, world.PharmacistId, world.StrangerId, _clock.UtcNow, CancellationToken.None);

        Assert.NotNull(refused);
        Assert.Equal("Pharmacy.BreakGlassRequired", refused!.Code);

        var opened = await new OpenBreakGlassAccessCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new OpenBreakGlassAccessCommand(world.StrangerId, "Ward rang about an interaction with a home medicine."),
                CancellationToken.None);

        Assert.True(opened.IsSuccess, opened.IsFailure ? opened.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Null(await BreakGlassGate.CheckAsync(
            _fixture.DbContext, world.PharmacistId, world.StrangerId, _clock.UtcNow, CancellationToken.None));

        // And it stops working when the window closes.
        Assert.NotNull(await BreakGlassGate.CheckAsync(
            _fixture.DbContext, world.PharmacistId, world.StrangerId,
            _clock.UtcNow.AddMinutes(BreakGlassRules.DefaultWindowMinutes + 1), CancellationToken.None));
    }

    [Fact]
    public async Task ACodedReason_HasToBeABreakGlassReason()
    {
        var world = await BuildAsync();
        var db = _fixture.DbContext;
        var breakGlass = ClinicalCatalog.Create(OpenBreakGlassAccessCommandHandler.BreakGlassReasonCatalog, "Break-Glass Access Reasons", null, null, isSystem: true);
        var cancellation = ClinicalCatalog.Create("reason-cancellation", "Cancellation Reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.AddRange(breakGlass, cancellation);
        var emergency = ClinicalCatalogItem.Create(breakGlass.Id, "EMERGENCY-CARE", "Emergency clinical care");
        var duplicate = ClinicalCatalogItem.Create(cancellation.Id, "DUPLICATE", "Duplicate order");
        db.ClinicalCatalogItems.AddRange(emergency, duplicate);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var handler = new OpenBreakGlassAccessCommandHandler(_fixture.UnitOfWork, db, _currentUser, _clock);

        var wrongCatalog = await handler.Handle(
            new OpenBreakGlassAccessCommand(world.StrangerId, "Ward rang about an interaction with a home medicine.", duplicate.Id),
            CancellationToken.None);
        Assert.Equal("BreakGlass.InvalidReason", wrongCatalog.FirstError.Code);

        var coded = await handler.Handle(
            new OpenBreakGlassAccessCommand(world.StrangerId, "Ward rang about an interaction with a home medicine.", emergency.Id),
            CancellationToken.None);
        Assert.True(coded.IsSuccess, coded.IsFailure ? coded.FirstError.Message : null);
    }

    [Fact]
    public async Task APatientPharmacyIsAlreadyLookingAfter_NeedsNothing()
    {
        var world = await BuildAsync();

        // The ordinary case: a pharmacist reading the chart of a patient whose order they hold.
        Assert.Null(await BreakGlassGate.CheckAsync(
            _fixture.DbContext, world.PharmacistId, world.PatientId, _clock.UtcNow, CancellationToken.None));
    }

    [Fact]
    public async Task OneGlassDoesNotOpenAnotherPharmacistsReading()
    {
        var world = await BuildAsync();

        await new OpenBreakGlassAccessCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new OpenBreakGlassAccessCommand(world.StrangerId, "Ward rang about an interaction with a home medicine."),
                CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        // Break-glass is one person's reading of one chart, not a door left open behind them.
        Assert.NotNull(await BreakGlassGate.CheckAsync(
            _fixture.DbContext, world.OtherPharmacistId, world.StrangerId, _clock.UtcNow, CancellationToken.None));
    }

    [Fact]
    public async Task TheReviewListHoldsItUntilSomebodyReadsTheReason()
    {
        var world = await BuildAsync();

        var opened = await new OpenBreakGlassAccessCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new OpenBreakGlassAccessCommand(world.StrangerId, "Ward rang about an interaction with a home medicine."),
                CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var waiting = await new BreakGlassReviewQueryHandler(_fixture.DbContext, _clock)
            .Handle(new BreakGlassReviewQuery(), CancellationToken.None);

        var row = Assert.Single(waiting.Value);
        Assert.True(row.NeedsReview);
        Assert.True(row.IsOpen);
        Assert.Equal(world.PharmacistId, row.AppUserId);

        _currentUser.UserId = world.OtherPharmacistId;

        var reviewed = await new ReviewBreakGlassAccessCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new ReviewBreakGlassAccessCommand(opened.Value, BreakGlassReviewOutcome.Appropriate),
                CancellationToken.None);

        Assert.True(reviewed.IsSuccess, reviewed.IsFailure ? reviewed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterwards = await new BreakGlassReviewQueryHandler(_fixture.DbContext, _clock)
            .Handle(new BreakGlassReviewQuery(), CancellationToken.None);

        Assert.Empty(afterwards.Value);
    }

    // ---- Fixture -----------------------------------------------------------------------------------

    private sealed record World(Guid PharmacistId, Guid OtherPharmacistId, Guid PatientId, Guid StrangerId);

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var other = AppUser.Create(
            "safety", "hash", PersonName.Create("Sam", "Safety"), ContactInfo.Create("safety@example.test"));
        db.AppUsers.AddRange(pharmacist, other);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Known", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        var stranger = Patient.Create(PersonName.Create("Other", "Patient"), new DateOnly(1975, 2, 3), BiologicalSex.Female);
        db.Patients.AddRange(patient, stranger);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var concept = MedicationConcept.Create("TEST-1", "Test medicine", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Test medicine", "1 g", MedicationRoute.Oral, "OD",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        // Only the first patient has an order that reached pharmacy.
        db.PharmacyOrders.Add(PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Test medicine 1 g", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(pharmacist.Id, other.Id, patient.Id, stranger.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
