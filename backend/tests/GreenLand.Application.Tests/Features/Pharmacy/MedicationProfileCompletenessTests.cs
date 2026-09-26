using GreenLand.Application.Features.Pharmacy.PatientProfile;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The eMAR correction rule (HIS-127, extended by HIS-160), tested on its own because it is the piece
/// every later reader of administrations has to copy. A recorded outcome is never rewritten, so a
/// correction is a new row.
///
/// <para>
/// <b>Since HIS-160 the link comes first.</b> <c>MedicationAdministration.CorrectsAdministrationId</c>
/// exists and mirrors <c>LaboratoryResult.CorrectsResultId</c>, so a correction written through
/// <c>CreateCorrection</c> says what it corrects. The slot <c>(MedicationOrderId, ScheduledAt)</c>
/// remains the fallback for rows carrying no link — every row written before that column existed —
/// which is why the inference tests below are unchanged and must stay so.
/// </para>
/// </summary>
public class MedicationProfileCorrectionRuleTests
{
    private static readonly Guid OrderId = Guid.NewGuid();
    private static readonly DateTimeOffset Slot = new(2026, 6, 10, 8, 0, 0, TimeSpan.Zero);

    private static AdministrationFact Fact(
        MedicationAdministrationStatus status, DateTimeOffset recordedAt,
        DateTimeOffset? administeredAt = null, DateTimeOffset? scheduledAt = null, Guid? orderId = null) =>
        new(Guid.NewGuid(), orderId ?? OrderId, "Morphine 10 mg", "10 mg", "IV",
            scheduledAt ?? Slot, administeredAt, Guid.NewGuid(), status, null, recordedAt);

    [Fact]
    public void AHeldDoseLaterGiven_IsOneDose_NotTwo()
    {
        var held = Fact(MedicationAdministrationStatus.Held, new DateTimeOffset(2026, 6, 10, 8, 5, 0, TimeSpan.Zero));
        var given = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero),
            administeredAt: new DateTimeOffset(2026, 6, 10, 8, 40, 0, TimeSpan.Zero));

        var events = AdministrationCorrections.Collapse([held, given]);

        var only = Assert.Single(events);
        Assert.Equal(MedicationAdministrationStatus.Given, only.Effective.Status);
        Assert.True(only.WasCorrected);
        Assert.Equal(held.Id, Assert.Single(only.Superseded).Id);

        // The whole point: two rows, one dose. Counting rows would say two.
        Assert.Equal(1, AdministrationCorrections.DosesGiven(events));
    }

    [Fact]
    public void ABackDatedCorrection_StillWins_BecauseRowsAreOrderedByWhenTheyWereWritten()
    {
        // The correction says the dose went in EARLIER than the original claimed -- which is usually
        // why it was raised. Ordering by AdministeredAt would pick the wrong row.
        var original = Fact(MedicationAdministrationStatus.Given,
            recordedAt: new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero),
            administeredAt: new DateTimeOffset(2026, 6, 10, 8, 55, 0, TimeSpan.Zero));
        var correction = Fact(MedicationAdministrationStatus.Refused,
            recordedAt: new DateTimeOffset(2026, 6, 10, 11, 0, 0, TimeSpan.Zero),
            administeredAt: new DateTimeOffset(2026, 6, 10, 8, 10, 0, TimeSpan.Zero));

        var only = Assert.Single(AdministrationCorrections.Collapse([original, correction]));

        Assert.Equal(MedicationAdministrationStatus.Refused, only.Effective.Status);
        Assert.Equal(0, AdministrationCorrections.DosesGiven([only]));
    }

    [Fact]
    public void ACorrectionRowRaisedButNotYetRecorded_DoesNotBlankTheOutcomeAlreadyOnTheChart()
    {
        var given = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 8, 30, 0, TimeSpan.Zero),
            administeredAt: new DateTimeOffset(2026, 6, 10, 8, 25, 0, TimeSpan.Zero));
        var blank = Fact(MedicationAdministrationStatus.Scheduled, new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero));

        var only = Assert.Single(AdministrationCorrections.Collapse([given, blank]));

        Assert.Equal(MedicationAdministrationStatus.Given, only.Effective.Status);
        Assert.Equal(1, AdministrationCorrections.DosesGiven([only]));
    }

    [Fact]
    public void TwoDifferentSlotsOnTheSameOrder_StayTwoDoses()
    {
        var morning = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 8, 5, 0, TimeSpan.Zero));
        var evening = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 20, 5, 0, TimeSpan.Zero),
            scheduledAt: new DateTimeOffset(2026, 6, 10, 20, 0, 0, TimeSpan.Zero));

        var events = AdministrationCorrections.Collapse([morning, evening]);

        Assert.Equal(2, events.Count);
        Assert.Equal(2, AdministrationCorrections.DosesGiven(events));
        Assert.All(events, e => Assert.False(e.WasCorrected));
    }

    [Fact]
    public void TheSameSlotOnDifferentOrders_IsNotACorrection()
    {
        var one = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 8, 5, 0, TimeSpan.Zero));
        var other = Fact(MedicationAdministrationStatus.Given, new DateTimeOffset(2026, 6, 10, 8, 6, 0, TimeSpan.Zero),
            orderId: Guid.NewGuid());

        Assert.Equal(2, AdministrationCorrections.Collapse([one, other]).Count);
    }

    // ---- HIS-160: the link is followed, and the inference above is untouched ----------------------

    [Fact]
    public void ACorrectionThatSaysWhatItCorrects_IsFollowedByTheLink()
    {
        var original = Fact(MedicationAdministrationStatus.Held, At(8, 5));
        var correction = Linked(original, MedicationAdministrationStatus.Given, At(8, 30));

        var only = Assert.Single(AdministrationCorrections.Collapse([original, correction]));

        Assert.Equal(correction.Id, only.Effective.Id);
        Assert.True(only.WasCorrected);
        Assert.Equal(original.Id, Assert.Single(only.Superseded).Id);
    }

    [Fact]
    public void ALinkedCorrectionIsFollowed_EvenWhenTheSlotDisagrees()
    {
        // The link has to win outright, not merely agree. A correction very often moves the scheduled
        // time as well -- the slot inference would put these in two different groups, and the dose would
        // be counted twice.
        var original = Fact(MedicationAdministrationStatus.Given, At(8, 5), administeredAt: At(8, 0));
        var correction = Linked(
            original, MedicationAdministrationStatus.Given, At(9, 0),
            scheduledAt: new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));

        var only = Assert.Single(AdministrationCorrections.Collapse([original, correction]));

        Assert.Equal(correction.Id, only.Effective.Id);
        Assert.Equal(1, AdministrationCorrections.DosesGiven([only]));
    }

    [Fact]
    public void ACorrectionOfACorrection_ResolvesToOneEvent()
    {
        var original = Fact(MedicationAdministrationStatus.Held, At(8, 5));
        var first = Linked(original, MedicationAdministrationStatus.Given, At(8, 30));
        var second = Linked(first, MedicationAdministrationStatus.Refused, At(9, 15));

        var only = Assert.Single(AdministrationCorrections.Collapse([original, first, second]));

        Assert.Equal(second.Id, only.Effective.Id);
        Assert.Equal(2, only.Superseded.Count);
    }

    [Fact]
    public void TwoSameInstantDosesWithNoLink_StillCollapse_ExactlyAsBefore()
    {
        // The documented trade, preserved for historical rows: two genuinely separate doses booked on one
        // order at the identical instant, neither saying anything about the other, are still read as one.
        // Over-counting doses is the dangerous direction, and nothing about HIS-160 changes that for data
        // written before it.
        var one = Fact(MedicationAdministrationStatus.Given, At(8, 5), administeredAt: At(8, 0));
        var other = Fact(MedicationAdministrationStatus.Given, At(8, 6), administeredAt: At(8, 1));

        var only = Assert.Single(AdministrationCorrections.Collapse([one, other]));

        Assert.Equal(1, AdministrationCorrections.DosesGiven([only]));
    }

    [Fact]
    public void ADoseAndACorrectionThatLandOnTheSameSlot_StayTwoEvents_BecauseTheLinkSaysSo()
    {
        // The half the link buys, and the case the inference could never get right.
        //
        // Two doses on one order at different slots: 08:00 and 09:00. The 08:00 one is then corrected,
        // and the correction moves its scheduled time to 09:00 -- which is routine, because a correction
        // is usually raised precisely to fix the time. The corrected dose and the genuine 09:00 dose now
        // occupy the same slot on the same order.
        //
        // The slot inference would read those as one administration and count ONE dose given where two
        // were. The link keeps them apart: the correction belongs to the 08:00 chain, whatever its
        // scheduled time now says.
        var eightOClock = Fact(
            MedicationAdministrationStatus.Given, At(8, 5),
            administeredAt: At(8, 0), scheduledAt: At(8, 0));

        var nineOClock = Fact(
            MedicationAdministrationStatus.Given, At(9, 5),
            administeredAt: At(9, 0), scheduledAt: At(9, 0));

        var correctionOfEight = Linked(
            eightOClock, MedicationAdministrationStatus.Given, At(9, 30),
            administeredAt: At(8, 10), scheduledAt: At(9, 0));

        var events = AdministrationCorrections.Collapse([eightOClock, nineOClock, correctionOfEight]);

        Assert.Equal(2, events.Count);
        Assert.Equal(2, AdministrationCorrections.DosesGiven(events));

        // And the correction, not the original, is the effective row of its own event.
        var corrected = Assert.Single(events, e => e.Effective.Id == correctionOfEight.Id);
        Assert.True(corrected.WasCorrected);
        Assert.Equal(eightOClock.Id, Assert.Single(corrected.Superseded).Id);
    }

    [Fact]
    public void TwoUnlinkedChainRootsAtOneSlot_StillCollapse_WhichIsTheDocumentedTrade()
    {
        // Deliberately asserting the limit of the fix rather than hiding it. If two rows that say nothing
        // about each other share a slot, they still read as one administration -- and so do any
        // corrections hanging off them, because the chain resolves to a root that is itself unlinked and
        // therefore identified by its slot. The link only separates what actually carries one.
        var one = Fact(MedicationAdministrationStatus.Held, At(7, 55));
        var other = Fact(MedicationAdministrationStatus.Held, At(7, 56));

        var a = Linked(one, MedicationAdministrationStatus.Given, At(8, 5));
        var b = Linked(other, MedicationAdministrationStatus.Given, At(8, 6));

        var only = Assert.Single(AdministrationCorrections.Collapse([one, other, a, b]));

        Assert.Equal(1, AdministrationCorrections.DosesGiven([only]));
    }

    [Fact]
    public void TheOrderingRuleIsUnchanged_LatestByAuditTimeNotByAdministeredTime()
    {
        // HIS-127's rule, re-asserted because HIS-160 must not disturb it: a correction very often
        // BACK-DATES the administration time, which is usually why it was raised. Ordering by
        // AdministeredAt would make the original win.
        var original = Fact(MedicationAdministrationStatus.Given, At(8, 5), administeredAt: At(8, 0));
        var correction = Linked(original, MedicationAdministrationStatus.Given, At(9, 0), administeredAt: At(7, 30));

        var only = Assert.Single(AdministrationCorrections.Collapse([original, correction]));

        Assert.Equal(correction.Id, only.Effective.Id);
        Assert.Equal(At(7, 30), only.Effective.AdministeredAt);
    }

    private static DateTimeOffset At(int hour, int minute) => new(2026, 6, 10, hour, minute, 0, TimeSpan.Zero);

    /// <summary>A correction that says what it corrects — the shape <c>CreateCorrection</c> produces.</summary>
    private static AdministrationFact Linked(
        AdministrationFact corrects, MedicationAdministrationStatus status, DateTimeOffset recordedAt,
        DateTimeOffset? administeredAt = null, DateTimeOffset? scheduledAt = null) =>
        new(Guid.NewGuid(), corrects.MedicationOrderId, corrects.MedicationName, corrects.Dose, corrects.Route,
            scheduledAt ?? corrects.ScheduledAt, administeredAt, Guid.NewGuid(), status, null, recordedAt,
            corrects.Id);
}

/// <summary>
/// §18 profile completeness (HIS-127): home medications, current medications, administrations,
/// allergies and labs, every figure carrying where it came from and how old it is, and the gaps
/// named rather than left blank.
/// </summary>
public class MedicationProfileCompletenessTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private GetMedicationProfileCompletenessQueryHandler Handler() => new(_fixture.DbContext, _clock, _currentUser);

    [Fact]
    public async Task Completeness_ShowsEverySectionWithItsSourceAndAge()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        var result = await Handler().Handle(new GetMedicationProfileCompletenessQuery(world.PatientId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var profile = result.Value;

        Assert.Equal(world.EncounterId, profile.EncounterId);

        var home = Assert.Single(profile.HomeMedications);
        Assert.Equal("Atenolol", home.MedicationName);
        Assert.Equal(MedicationSource.Home, home.MedicationSource);
        Assert.Equal("Medication history (home list)", home.Provenance.Source);
        Assert.Equal("Pat Pharm", home.Provenance.RecordedBy);
        Assert.NotNull(home.Provenance.AgeDays);

        Assert.Contains(profile.CurrentMedications, m => m.MedicationName == "Atenolol");
        Assert.Contains(profile.CurrentMedications, m => m.MedicationName == "Morphine");
        Assert.All(profile.CurrentMedications, m => Assert.Equal("Prescriber order", m.Provenance.Source));

        var allergy = Assert.Single(profile.Allergies);
        Assert.Equal("Penicillin", allergy.Allergen);
        Assert.Equal("Allergy record", allergy.Provenance.Source);
        Assert.Equal("Pat Pharm", allergy.Provenance.RecordedBy);
        Assert.Equal(2, allergy.Provenance.AgeDays); // recorded on the 8th, read on the 10th
        Assert.False(allergy.Provenance.IsUnverified);

        var lab = Assert.Single(profile.Labs);
        Assert.Equal("Creatinine", lab.TestName);
        Assert.Equal("Laboratory (Central lab)", lab.Provenance.Source);
        Assert.Equal(1, lab.Provenance.AgeDays);
        Assert.False(lab.Provenance.IsUnverified);

        var administration = Assert.Single(profile.Administrations);
        Assert.Equal("Morphine", administration.MedicationName);
        Assert.Equal("Given", administration.Status);
        Assert.Equal("eMAR", administration.Provenance.Source);
        Assert.Equal("Nora Nurse", administration.Provenance.RecordedBy);
    }

    [Fact]
    public async Task Completeness_CountsDosesFromCollapsedEvents_AndShowsTheRowCountBesideIt()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        // The 08:00 morphine dose was held, then corrected to given. Two rows, one dose.
        await ProfileWorld.AddAdministrationAsync(
            _fixture, world.PatientId, world.MorphineOrderId, "Morphine",
            scheduledAt: new DateTimeOffset(2026, 6, 10, 8, 0, 0, TimeSpan.Zero),
            outcome: a => a.RecordNotGiven(
                MedicationAdministrationStatus.Held, world.NurseId, new DateTimeOffset(2026, 6, 10, 8, 5, 0, TimeSpan.Zero),
                "Blood pressure too low"),
            recordedAt: new DateTimeOffset(2026, 6, 10, 8, 5, 0, TimeSpan.Zero));

        var profile = (await Handler().Handle(
            new GetMedicationProfileCompletenessQuery(world.PatientId), CancellationToken.None)).Value;

        var administration = Assert.Single(profile.Administrations);
        Assert.Equal("Given", administration.Status);
        Assert.True(administration.WasCorrected);

        var superseded = Assert.Single(administration.CorrectionHistory);
        Assert.Equal("Held", superseded.Status);
        Assert.Equal("Blood pressure too low", superseded.NotGivenReason);
        Assert.Equal("eMAR (corrected)", administration.Provenance.Source);

        Assert.Equal(1, profile.DosesGiven);
        Assert.Equal(2, profile.AdministrationRowsRead); // the difference is shown, not hidden
    }

    [Fact]
    public async Task Completeness_CorrectedLabResult_ReplacesTheOneItSuperseded()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        var original = await _fixture.DbContext.LaboratoryResults.FindAsync(world.CreatinineResultId);
        var correction = original!.CreateCorrection(
            numericResult: 180m, textResult: null, abnormalFlag: true, criticalFlag: false,
            interpretation: null, comments: "Re-run", verifiedBy: world.PharmacistId,
            resultedAt: new DateTimeOffset(2026, 6, 9, 18, 0, 0, TimeSpan.Zero));
        _fixture.DbContext.LaboratoryResults.Add(correction);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var profile = (await Handler().Handle(
            new GetMedicationProfileCompletenessQuery(world.PatientId), CancellationToken.None)).Value;

        // A lab result DOES link its correction, so it is followed rather than inferred.
        var lab = Assert.Single(profile.Labs);
        Assert.Equal(180m, lab.NumericResult);
        Assert.True(lab.SupersedesAnEarlierResult);
        Assert.Equal("Corrected", lab.Status);
    }

    [Fact]
    public async Task Completeness_NamesEveryGap_RatherThanLeavingTheSectionBlank()
    {
        var patient = Patient.Create(PersonName.Create("Bare", "Record"), new DateOnly(1980, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();
        _currentUser.UserId = await ProfileWorld.OpenGlassAsync(_fixture, patient.Id, _clock.UtcNow);

        var profile = (await Handler().Handle(
            new GetMedicationProfileCompletenessQuery(patient.Id), CancellationToken.None)).Value;

        Assert.Null(profile.EncounterId);
        Assert.Empty(profile.HomeMedications);

        var sections = profile.Gaps.Select(g => g.Section).ToList();
        Assert.Contains("HomeMedications", sections);
        Assert.Contains("Allergies", sections);
        Assert.Contains("Labs", sections);

        // The distinction that matters clinically: nothing recorded is not "no known allergies".
        Assert.Contains(profile.Gaps, g => g.Message.Contains("not the same as", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Completeness_AnUnconfirmedAllergy_IsShownAndFlagged_NotHidden()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        _fixture.DbContext.Allergies.Add(Allergy.Create(
            world.PatientId, AllergyCategory.Medication, "Sulfa", "Reported by family", AllergySeverity.Moderate,
            AllergyCriticality.Low, AllergyVerificationStatus.Unconfirmed, world.PharmacistId,
            new DateTimeOffset(2026, 6, 9, 9, 0, 0, TimeSpan.Zero)));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var profile = (await Handler().Handle(
            new GetMedicationProfileCompletenessQuery(world.PatientId), CancellationToken.None)).Value;

        var sulfa = Assert.Single(profile.Allergies, a => a.Allergen == "Sulfa");
        Assert.True(sulfa.Provenance.IsUnverified);
        Assert.Contains(profile.Gaps, g => g.Section == "Allergies" && g.Message.Contains("Sulfa", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Completeness_OfAPatientWithNoPharmacyOrder_NeedsBreakGlass()
    {
        // A second read path into the same chart must not be a way around §47's gate.
        var stranger = Patient.Create(PersonName.Create("Not", "Mine"), new DateOnly(1970, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(stranger);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new GetMedicationProfileCompletenessQuery(stranger.Id), CancellationToken.None);

        Assert.Equal("Pharmacy.BreakGlassRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Completeness_OfAnUnknownPatient_IsNotFound()
    {
        var result = await Handler().Handle(new GetMedicationProfileCompletenessQuery(Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// §18's single "what changed since admission" view (HIS-127): the home list beside what the patient
/// is on now, with the reconciliation decision recorded for each, and the rows where the decision and
/// the chart disagree surfaced rather than reconciled by guesswork.
/// </summary>
public class MedicationProfileChangesSinceAdmissionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private GetMedicationChangesSinceAdmissionQueryHandler Handler() => new(_fixture.DbContext, _clock, _currentUser);

    [Fact]
    public async Task Changes_ClassifiesContinuedStoppedChangedAndStartedInHospital()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        // Atenolol at home, same regimen in hospital, decided Continue.
        await ProfileWorld.DecideAsync(_fixture, world, world.HomeAtenololOrderId, MedicationReconciliationClassification.Continue);

        // Metformin at home, a different dose in hospital, decided Modify.
        var homeMetformin = await ProfileWorld.AddOrderAsync(
            _fixture, world, "Metformin", "500 mg", "BD", MedicationSource.Home);
        await ProfileWorld.AddOrderAsync(_fixture, world, "Metformin", "1 g", "BD", MedicationSource.Inpatient);
        await ProfileWorld.DecideAsync(_fixture, world, homeMetformin, MedicationReconciliationClassification.Modify);

        // Warfarin at home, nothing in hospital, decided Stop.
        var homeWarfarin = await ProfileWorld.AddOrderAsync(_fixture, world, "Warfarin", "3 mg", "OD", MedicationSource.Home);
        await ProfileWorld.DecideAsync(_fixture, world, homeWarfarin, MedicationReconciliationClassification.Stop);

        var result = await Handler().Handle(new GetMedicationChangesSinceAdmissionQuery(world.PatientId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var changes = result.Value.Changes;

        var atenolol = Assert.Single(changes, c => c.MedicationName == "Atenolol");
        Assert.Equal(MedicationChangeKind.Continued, atenolol.Kind);
        Assert.Equal(MedicationReconciliationClassification.Continue, atenolol.Decision);
        Assert.Equal(MedicationTransitionType.Admission, atenolol.Transition);
        Assert.Equal("Pat Pharm", atenolol.DecidedBy);
        Assert.Null(atenolol.Discrepancy);

        var metformin = Assert.Single(changes, c => c.MedicationName == "Metformin");
        Assert.Equal(MedicationChangeKind.Changed, metformin.Kind);
        Assert.Equal("500 mg", metformin.AtHome!.Dose);
        Assert.Equal("1 g", metformin.Now!.Dose);

        var warfarin = Assert.Single(changes, c => c.MedicationName == "Warfarin");
        Assert.Equal(MedicationChangeKind.Stopped, warfarin.Kind);
        Assert.Null(warfarin.Now);

        // Morphine was never on the home list.
        var morphine = Assert.Single(changes, c => c.MedicationName == "Morphine");
        Assert.Equal(MedicationChangeKind.StartedInHospital, morphine.Kind);
        Assert.Null(morphine.AtHome);
        Assert.Equal(MedicationSource.Inpatient, morphine.Now!.MedicationSource);
    }

    [Fact]
    public async Task Changes_AHomeMedicationNobodyDecidedAbout_IsNotReconciled_EvenWhenAnOrderExists()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        var changes = (await Handler().Handle(
            new GetMedicationChangesSinceAdmissionQuery(world.PatientId), CancellationToken.None)).Value;

        var atenolol = Assert.Single(changes.Changes, c => c.MedicationName == "Atenolol");
        Assert.Equal(MedicationChangeKind.NotReconciled, atenolol.Kind);
        Assert.Null(atenolol.Decision);
        Assert.NotNull(atenolol.Now); // the matching order is still reported; the decision is what is missing
        Assert.Equal(1, changes.UnreconciledCount);
    }

    [Fact]
    public async Task Changes_WhenTheRecordedDecisionAndTheChartDisagree_ItIsADiscrepancy_AndItSortsFirst()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        // Decided "stop" at admission, yet the inpatient atenolol order is active.
        await ProfileWorld.DecideAsync(_fixture, world, world.HomeAtenololOrderId, MedicationReconciliationClassification.Stop);

        var changes = (await Handler().Handle(
            new GetMedicationChangesSinceAdmissionQuery(world.PatientId), CancellationToken.None)).Value;

        Assert.Equal(1, changes.DiscrepancyCount);
        Assert.Equal("Atenolol", changes.Changes[0].MedicationName); // discrepancies come first
        Assert.Contains("stopped at admission", changes.Changes[0].Discrepancy!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changes_ALaterDecisionAmendsTheEarlierOne_AndSaysSo()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        await ProfileWorld.DecideAsync(
            _fixture, world, world.HomeAtenololOrderId, MedicationReconciliationClassification.Stop,
            performedAt: new DateTimeOffset(2026, 6, 8, 9, 0, 0, TimeSpan.Zero));
        await ProfileWorld.DecideAsync(
            _fixture, world, world.HomeAtenololOrderId, MedicationReconciliationClassification.Continue,
            performedAt: new DateTimeOffset(2026, 6, 9, 9, 0, 0, TimeSpan.Zero), notes: "Restarted on review");

        var changes = (await Handler().Handle(
            new GetMedicationChangesSinceAdmissionQuery(world.PatientId), CancellationToken.None)).Value;

        var atenolol = Assert.Single(changes.Changes, c => c.MedicationName == "Atenolol");
        Assert.Equal(MedicationReconciliationClassification.Continue, atenolol.Decision);
        Assert.Equal("Restarted on review", atenolol.DecisionNotes);
        Assert.True(atenolol.DecisionWasAmended);

        // The amended decision agrees with the chart, so the earlier "stop" must not still read as one.
        Assert.Equal(0, changes.DiscrepancyCount);
    }

    [Fact]
    public async Task Changes_AContinuedMedicationWithNoActiveOrder_IsADiscrepancy()
    {
        var world = await ProfileWorld.SeedAsync(_fixture, _clock);

        var homeStatin = await ProfileWorld.AddOrderAsync(_fixture, world, "Simvastatin", "20 mg", "ON", MedicationSource.Home);
        await ProfileWorld.DecideAsync(_fixture, world, homeStatin, MedicationReconciliationClassification.Continue);

        var changes = (await Handler().Handle(
            new GetMedicationChangesSinceAdmissionQuery(world.PatientId), CancellationToken.None)).Value;

        var statin = Assert.Single(changes.Changes, c => c.MedicationName == "Simvastatin");
        Assert.Equal(MedicationChangeKind.Stopped, statin.Kind);
        Assert.Contains("continued at admission", statin.Discrepancy!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changes_ForAPatientWithNoEncounter_AreRefusedRatherThanGuessed()
    {
        var patient = Patient.Create(PersonName.Create("No", "Encounter"), new DateOnly(1975, 5, 5), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();
        _currentUser.UserId = await ProfileWorld.OpenGlassAsync(_fixture, patient.Id, _clock.UtcNow);

        var result = await Handler().Handle(new GetMedicationChangesSinceAdmissionQuery(patient.Id), CancellationToken.None);

        Assert.Equal("Patient.NoEncounter", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}

// ---- Shared seeding ------------------------------------------------------------------------------

internal sealed record ProfileWorld(
    Guid PatientId,
    Guid EncounterId,
    Guid PharmacistId,
    Guid NurseId,
    Guid HomeAtenololOrderId,
    Guid MorphineOrderId,
    Guid CreatinineResultId)
{
    internal static async Task<ProfileWorld> SeedAsync(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock)
    {
        var db = fixture.DbContext;

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var nurse = AppUser.Create("nurse", "hash", PersonName.Create("Nora", "Nurse"), ContactInfo.Create("nurse@example.test"));
        db.AppUsers.AddRange(pharmacist, nurse);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1960, 3, 4), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main",
            new DateTimeOffset(2026, 6, 8, 8, 0, 0, TimeSpan.Zero), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        db.Allergies.Add(Allergy.Create(
            patient.Id, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, pharmacist.Id,
            new DateTimeOffset(2026, 6, 8, 9, 0, 0, TimeSpan.Zero)));

        // LaboratoryResult.ClinicalOrderId is a real FK, so the order it came from is real too.
        var labOrder = ClinicalOrder.Create(
            patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, pharmacist.Id,
            "Renal function before dosing", new DateTimeOffset(2026, 6, 9, 7, 0, 0, TimeSpan.Zero));
        db.ClinicalOrders.Add(labOrder);

        var creatinine = LaboratoryResult.Create(
            patient.Id, labOrder.Id, LaboratoryDomain.Chemistry, "Creatinine",
            resultedAt: new DateTimeOffset(2026, 6, 9, 9, 0, 0, TimeSpan.Zero),
            numericResult: 140m, unit: "umol/L", referenceRange: "60-110", abnormalFlag: true,
            performingLaboratory: "Central lab");
        creatinine.Verify(pharmacist.Id, new DateTimeOffset(2026, 6, 9, 10, 0, 0, TimeSpan.Zero));
        db.LaboratoryResults.Add(creatinine);
        await db.SaveChangesAsync();

        var world = new ProfileWorld(patient.Id, encounter.Id, pharmacist.Id, nurse.Id, Guid.Empty, Guid.Empty, creatinine.Id);

        var homeAtenolol = await AddOrderAsync(fixture, world, "Atenolol", "50 mg", "OD", MedicationSource.Home);
        await AddOrderAsync(fixture, world, "Atenolol", "50 mg", "OD", MedicationSource.Inpatient);
        var morphine = await AddOrderAsync(fixture, world, "Morphine", "10 mg", "PRN", MedicationSource.Inpatient);

        // The working relationship BreakGlassGate looks for: an order that reached pharmacy. Both new
        // reads go through that gate, so without this the seeded pharmacist is a stranger to the chart.
        db.PharmacyOrders.Add(PharmacyOrder.Create(
            morphine, patient.Id, encounter.Id, "Morphine 10 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 8), new DateTimeOffset(2026, 6, 8, 11, 0, 0, TimeSpan.Zero)));
        await db.SaveChangesAsync();

        world = world with { HomeAtenololOrderId = homeAtenolol, MorphineOrderId = morphine };

        await AddAdministrationAsync(
            fixture, patient.Id, morphine, "Morphine",
            scheduledAt: new DateTimeOffset(2026, 6, 10, 8, 0, 0, TimeSpan.Zero),
            outcome: a => a.RecordGiven(nurse.Id, new DateTimeOffset(2026, 6, 10, 8, 10, 0, TimeSpan.Zero)),
            recordedAt: new DateTimeOffset(2026, 6, 10, 8, 10, 0, TimeSpan.Zero));

        db.ChangeTracker.Clear();
        return world;
    }

    /// <summary>
    /// A reader with no pharmacy order on the patient reads the chart through the glass (spec §47).
    /// Returns the reader's id: the break-glass row has a real FK to AppUsers, so the reader has to
    /// be a real user rather than a Guid the test made up.
    /// </summary>
    internal static async Task<Guid> OpenGlassAsync(SqliteInMemoryFixture fixture, Guid patientId, DateTimeOffset now)
    {
        var reader = AppUser.Create("reader", "hash", PersonName.Create("Reed", "Reader"), ContactInfo.Create("reader@example.test"));
        fixture.DbContext.AppUsers.Add(reader);
        await fixture.DbContext.SaveChangesAsync();

        fixture.DbContext.PharmacyBreakGlassAccesses.Add(PharmacyBreakGlassAccess.Open(
            reader.Id, patientId, "Reviewing the chart before a ward round.", now.AddMinutes(-5)));
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();
        return reader.Id;
    }

    internal static async Task<Guid> AddOrderAsync(
        SqliteInMemoryFixture fixture, ProfileWorld world, string name, string dose, string frequency, MedicationSource source)
    {
        var order = MedicationOrder.Create(
            world.PatientId, world.EncounterId, name, dose, MedicationRoute.Oral, frequency,
            new DateOnly(2026, 6, 8), world.PharmacistId, source);
        fixture.DbContext.MedicationOrders.Add(order);
        await fixture.DbContext.SaveChangesAsync();
        return order.Id;
    }

    internal static async Task DecideAsync(
        SqliteInMemoryFixture fixture, ProfileWorld world, Guid medicationOrderId,
        MedicationReconciliationClassification classification, DateTimeOffset? performedAt = null, string? notes = null)
    {
        fixture.DbContext.MedicationReconciliations.Add(MedicationReconciliation.Create(
            world.PatientId, world.EncounterId, medicationOrderId, MedicationTransitionType.Admission,
            classification, world.PharmacistId,
            performedAt ?? new DateTimeOffset(2026, 6, 8, 10, 0, 0, TimeSpan.Zero), notes));
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// Writes one eMAR row and then stamps its <c>CreatedAt</c>, because that is what orders
    /// corrections and the audit interceptor's clock has millisecond-scale resolution -- two rows
    /// written a test apart would otherwise tie and the collapse would be decided by a random Guid.
    /// </summary>
    internal static async Task AddAdministrationAsync(
        SqliteInMemoryFixture fixture, Guid patientId, Guid medicationOrderId, string medicationName,
        DateTimeOffset scheduledAt, Action<MedicationAdministration> outcome, DateTimeOffset recordedAt)
    {
        var administration = MedicationAdministration.Create(patientId, medicationOrderId, medicationName, scheduledAt, "10 mg", "IV");
        outcome(administration);
        fixture.DbContext.MedicationAdministrations.Add(administration);
        await fixture.DbContext.SaveChangesAsync();

        administration.CreatedAt = recordedAt;
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();
    }
}
