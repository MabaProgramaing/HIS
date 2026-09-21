using GreenLand.Application.Features.Pharmacy.Stewardship;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The stewardship arithmetic (spec §23; HIS-089). These are the numbers a programme reports to its
/// infection-control committee and, in several jurisdictions, upward from there, so they are tested
/// against their definitions rather than against whatever the code happens to do.
/// </summary>
public class StewardshipMathTests
{
    private static readonly DateOnly WindowStart = new(2026, 6, 1);
    private static readonly DateOnly WindowEnd = new(2026, 6, 30);

    [Fact]
    public void DaysOfTherapy_CountsBothEndsOfTheCourse()
    {
        // A course that starts and stops on the same day is one day of therapy, not zero.
        Assert.Equal(1, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 10), WindowStart, WindowEnd));

        // The 10th to the 14th inclusive is five days.
        Assert.Equal(5, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 14), WindowStart, WindowEnd));

        // A course still running counts to the end of the window.
        Assert.Equal(21, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 6, 10), null, WindowStart, WindowEnd));
    }

    [Fact]
    public void DaysOfTherapy_ClipsToTheWindow_AndNeverGoesNegative()
    {
        // Started in May, stopped in July: the whole window counts, and only the window.
        Assert.Equal(30, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 5, 20), new DateOnly(2026, 7, 5), WindowStart, WindowEnd));

        // Finished before the window opened.
        Assert.Equal(0, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 20), WindowStart, WindowEnd));

        // Starts after the window closed.
        Assert.Equal(0, StewardshipMath.DaysOfTherapy(new DateOnly(2026, 7, 1), null, WindowStart, WindowEnd));
    }

    [Fact]
    public void DaysOfTherapyPerThousandPatientDays_IsTheRateTheCommitteeReports()
    {
        // 450 days of therapy over 1200 patient-days is 375.0 per 1000.
        Assert.Equal(375.0m, StewardshipMath.PerThousandPatientDays(450, 1200));

        // No patient-days is no rate. Dividing by zero here would print a confident number about an
        // empty hospital.
        Assert.Equal(0m, StewardshipMath.PerThousandPatientDays(10, 0));
    }

    [Fact]
    public void TheIntravenousToOralRule_NeedsAnOralForm_ADripAndTimeEnoughForTheQuestionToBeFair()
    {
        Assert.True(StewardshipMath.IsIntravenousToOralCandidate(
            isIntravenous: true, hasOralEquivalent: true, alreadySwitched: false, daysOfTherapy: 3));

        // Day one of an intravenous course is not a switch opportunity; it is the treatment.
        Assert.False(StewardshipMath.IsIntravenousToOralCandidate(
            isIntravenous: true, hasOralEquivalent: true, alreadySwitched: false, daysOfTherapy: 1));

        // No oral form of this agent: nothing to switch to, and flagging it would train people to
        // ignore the flag.
        Assert.False(StewardshipMath.IsIntravenousToOralCandidate(
            isIntravenous: true, hasOralEquivalent: false, alreadySwitched: false, daysOfTherapy: 5));

        Assert.False(StewardshipMath.IsIntravenousToOralCandidate(
            isIntravenous: false, hasOralEquivalent: true, alreadySwitched: false, daysOfTherapy: 5));

        Assert.False(StewardshipMath.IsIntravenousToOralCandidate(
            isIntravenous: true, hasOralEquivalent: true, alreadySwitched: true, daysOfTherapy: 5));
    }

    [Fact]
    public void ADeEscalationOpportunity_IsACultureBackAndNobodyHavingNarrowedIt()
    {
        Assert.True(StewardshipMath.IsDeEscalationOpportunity(hasCultureResult: true, alreadyDeEscalated: false));
        Assert.False(StewardshipMath.IsDeEscalationOpportunity(hasCultureResult: true, alreadyDeEscalated: true));

        // Empirical therapy with nothing back from the laboratory is not an opportunity yet.
        Assert.False(StewardshipMath.IsDeEscalationOpportunity(hasCultureResult: false, alreadyDeEscalated: false));
    }

    [Fact]
    public void ThePrescribersOwnPlan_BeatsThePolicyCeiling()
    {
        // Fourteen days is the default ceiling, so day fifteen is an exception.
        Assert.True(StewardshipMath.IsDurationExceeded(15, plannedDurationDays: null, policyMaxDays: 14));
        Assert.False(StewardshipMath.IsDurationExceeded(14, plannedDurationDays: null, policyMaxDays: 14));

        // A six-week endocarditis course is not an exception on day twenty; it is the plan.
        Assert.False(StewardshipMath.IsDurationExceeded(20, plannedDurationDays: 42, policyMaxDays: 14));
        Assert.True(StewardshipMath.IsDurationExceeded(43, plannedDurationDays: 42, policyMaxDays: 14));

        // A plan shorter than the ceiling binds too.
        Assert.True(StewardshipMath.IsDurationExceeded(6, plannedDurationDays: 5, policyMaxDays: 14));
    }

    [Fact]
    public void TheReviewFallsDue_OnThePolicysIntervalUnlessSomebodyMovedIt()
    {
        var start = new DateOnly(2026, 6, 1);

        Assert.Equal(new DateOnly(2026, 6, 4), StewardshipMath.ReviewDue(start, null, 3));
        Assert.Equal(new DateOnly(2026, 6, 2), StewardshipMath.ReviewDue(start, new DateOnly(2026, 6, 2), 3));
    }

    [Fact]
    public void TheGate_PolicesAntimicrobialsAtOrAboveTheThreshold_AndNothingElse()
    {
        Assert.True(AntimicrobialStewardshipGate.RequiresAuthorization(
            AntimicrobialRestrictionLevel.ApprovalRequired, AntimicrobialRestrictionLevel.Restricted));

        Assert.True(AntimicrobialStewardshipGate.RequiresAuthorization(
            AntimicrobialRestrictionLevel.Restricted, AntimicrobialRestrictionLevel.Restricted));

        Assert.False(AntimicrobialStewardshipGate.RequiresAuthorization(
            AntimicrobialRestrictionLevel.Monitored, AntimicrobialRestrictionLevel.Restricted));

        // Paracetamol is not an antimicrobial, whatever the threshold says.
        Assert.False(AntimicrobialStewardshipGate.RequiresAuthorization(
            AntimicrobialRestrictionLevel.NotAntimicrobial, AntimicrobialRestrictionLevel.Restricted));
    }

    [Fact]
    public void APolicyThatWouldGateEveryMedicine_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => AntimicrobialPolicy.Create(
            null, AntimicrobialRestrictionLevel.NotAntimicrobial, 3, 14, false));

        Assert.Throws<ArgumentOutOfRangeException>(() => AntimicrobialPolicy.Create(
            null, AntimicrobialRestrictionLevel.Restricted, 0, 14, false));
    }
}

/// <summary>The stewardship gate and the worklist against a real order (spec §23; HIS-089).</summary>
public class AntimicrobialStewardshipTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new()
    {
        UserId = Guid.NewGuid(),
        GrantedPermissions = ["pharmacy:verification:perform", "pharmacy:stewardship:record", "pharmacy:stewardship:read"],
    };

    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));

    private VerifyPharmacyOrderCommandHandler Verifier() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture),
            PharmacyTestData.CdsRules(_fixture));

    private AntimicrobialPolicyResolver Policies() => new(_fixture.DbContext);

    [Fact]
    public async Task ARestrictedAntimicrobial_IsNotSigned_UntilSomebodyHasApprovedIt()
    {
        var world = await BuildWorldAsync(AntimicrobialRestrictionLevel.Restricted);

        // The hospital polices restricted agents and above.
        _fixture.DbContext.AntimicrobialPolicies.Add(AntimicrobialPolicy.Create(
            null, AntimicrobialRestrictionLevel.Restricted, 3, 14, requireIndication: false));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var blocked = await Verifier().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("PharmacyOrder.StewardshipAuthorizationRequired", blocked.FirstError.Code);

        // A clarification is not a signature and is not gated.
        var clarification = await Verifier().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.ClarificationRequired, "Which indication?", false, null),
            CancellationToken.None);

        Assert.True(clarification.IsSuccess, clarification.IsFailure ? clarification.FirstError.Message : null);

        // With an approved request it goes through. Approved by somebody other than the pharmacist
        // who raised it: requester is not approver (spec §47; HIS-099).
        var request = PharmacyAuthorizationRequest.Create(
            PharmacyAuthorizationKind.RestrictedMedication, _currentUser.UserId!.Value, _clock.UtcNow,
            pharmacyOrderId: world.OrderId, medicationConceptId: world.ConceptId, patientId: world.PatientId);
        request.Approve(_clock.UtcNow, world.PrescriberId, "Infectious diseases reviewed");
        _fixture.DbContext.PharmacyAuthorizationRequests.Add(request);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var verified = await Verifier().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
    }

    [Fact]
    public async Task BelowTheThreshold_NothingIsGated()
    {
        var world = await BuildWorldAsync(AntimicrobialRestrictionLevel.Monitored);

        _fixture.DbContext.AntimicrobialPolicies.Add(AntimicrobialPolicy.Create(
            null, AntimicrobialRestrictionLevel.Restricted, 3, 14, requireIndication: false));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var verified = await Verifier().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
    }

    [Fact]
    public async Task WithNothingConfigured_OnlyApprovalRequiredAgentsAreGated()
    {
        var resolved = await Policies().ResolveAsync(null, CancellationToken.None);

        Assert.Equal(AntimicrobialPolicyResolver.BuiltInScope, resolved.ScopeSource);
        Assert.Equal(AntimicrobialRestrictionLevel.ApprovalRequired, resolved.AuthorizationThreshold);
        Assert.Equal(3, resolved.ReviewIntervalDays);
        Assert.Equal(14, resolved.MaxDurationDays);

        var world = await BuildWorldAsync(AntimicrobialRestrictionLevel.Restricted);

        // Restricted is below the built-in threshold, so the formulary gate is the only one that
        // applies and this order is not held.
        var verified = await Verifier().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
    }

    [Fact]
    public async Task TheWorklist_NamesTheQuestionWorthAskingAboutEachCourse()
    {
        var world = await BuildWorldAsync(AntimicrobialRestrictionLevel.Restricted, oralEquivalent: true);

        var recorder = new RecordAntimicrobialCourseCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, Policies());

        // Started six days ago, a culture is back, nobody has narrowed it, and the default ceiling
        // is fourteen days.
        _clock.UtcNow = new DateTimeOffset(2026, 6, 4, 9, 0, 0, TimeSpan.Zero);

        var recorded = await recorder.Handle(
            new RecordAntimicrobialCourseCommand(
                world.OrderId,
                IndicationItemId: world.IndicationItemId,
                CultureLaboratoryResultId: world.CultureResultId,
                PlannedDurationDays: 7,
                StartDate: new DateOnly(2026, 6, 4)),
            CancellationToken.None);

        Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);

        _clock.UtcNow = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero);
        _fixture.DbContext.ChangeTracker.Clear();

        var worklist = await new StewardshipWorklistQueryHandler(_fixture.DbContext, _clock, Policies())
            .Handle(new StewardshipWorklistQuery(), CancellationToken.None);

        Assert.True(worklist.IsSuccess, worklist.IsFailure ? worklist.FirstError.Message : null);
        var row = Assert.Single(worklist.Value);

        Assert.Equal(world.OrderId, row.PharmacyOrderId);
        Assert.Equal(7, row.DaysOfTherapy);
        Assert.True(row.HasIndication);
        Assert.True(row.HasCultureResult);
        Assert.True(row.DeEscalationOpportunity);
        Assert.True(row.IntravenousToOralCandidate);
        Assert.Equal(world.OralConceptId, row.OralEquivalentConceptId);

        // The review fell due on the 7th and nobody has moved it.
        Assert.Equal(new DateOnly(2026, 6, 7), row.ReviewDueDate);
        Assert.True(row.ReviewDue);

        // Seven days planned, seven days run: at the plan, not past it.
        Assert.False(row.DurationExceeded);
        Assert.False(row.IsAuthorized);

        // Stopping it takes it off the rounds, and a de-escalation is recorded as one.
        var stop = await new StopAntimicrobialCourseCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new StopAntimicrobialCourseCommand(row.CourseId, AntimicrobialStopReason.DeEscalated), CancellationToken.None);

        Assert.True(stop.IsSuccess, stop.IsFailure ? stop.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var after = await new StewardshipWorklistQueryHandler(_fixture.DbContext, _clock, Policies())
            .Handle(new StewardshipWorklistQuery(), CancellationToken.None);

        Assert.Empty(after.Value);

        var course = await _fixture.DbContext.AntimicrobialCourses.SingleAsync(c => c.Id == row.CourseId);
        Assert.True(course.IsDeEscalated);
        Assert.Equal(AntimicrobialStopReason.DeEscalated, course.StopReason);
    }

    [Fact]
    public async Task ACourseIsNotRecordedAgainstAMedicineThatIsNotAnAntimicrobial()
    {
        var world = await BuildWorldAsync(AntimicrobialRestrictionLevel.NotAntimicrobial);

        var result = await new RecordAntimicrobialCourseCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _clock, Policies())
            .Handle(new RecordAntimicrobialCourseCommand(world.OrderId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AntimicrobialCourse.NotAnAntimicrobial", result.FirstError.Code);
    }

    private sealed record World(
        Guid OrderId, Guid PatientId, Guid ConceptId, Guid? OralConceptId, Guid IndicationItemId, Guid CultureResultId,
        Guid PrescriberId);

    private async Task<World> BuildWorldAsync(AntimicrobialRestrictionLevel level, bool oralEquivalent = false)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create("prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));
        db.AppUsers.AddRange(pharmacist, prescriber);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-8), providerId: prescriber.Id);
        db.Encounters.Add(encounter);

        var indications = ClinicalCatalog.Create("antimicrobial-indication", "Antimicrobial Indications", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(indications);
        await db.SaveChangesAsync();

        var indication = ClinicalCatalogItem.Create(indications.Id, "HAP", "Hospital-acquired pneumonia");
        db.ClinicalCatalogItems.Add(indication);

        var labOrder = ClinicalOrder.Create(
            patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, prescriber.Id, "Blood culture",
            _clock.UtcNow.AddDays(-4));
        db.ClinicalOrders.Add(labOrder);

        var culture = LaboratoryResult.Create(
            patient.Id, labOrder.Id, LaboratoryDomain.Microbiology, "Blood culture", textResult: "E. coli",
            resultedAt: _clock.UtcNow.AddDays(-2));
        db.LaboratoryResults.Add(culture);

        Guid? oralConceptId = null;

        if (oralEquivalent)
        {
            var oral = MedicationConcept.Create("LEVO-PO", "Levofloxacin oral", catalogs.DoseFormId, catalogs.RouteId);
            db.MedicationConcepts.Add(oral);
            await db.SaveChangesAsync();
            oralConceptId = oral.Id;
        }

        var concept = MedicationConcept.Create(
            "LEVO-IV", "Levofloxacin", catalogs.DoseFormId, catalogs.RouteId, antimicrobialLevel: level);

        if (oralConceptId is { } oralId)
            concept.LinkOralEquivalent(oralId);

        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Levofloxacin", "750 mg", MedicationRoute.IV, "OD", new DateOnly(2026, 6, 4),
            prescriber.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Levofloxacin 750 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 4), _clock.UtcNow.AddDays(-6), concept.Id, doseDisplay: "750 mg", doseValue: 750m);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, patient.Id, concept.Id, oralConceptId, indication.Id, culture.Id, prescriber.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
