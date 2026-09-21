using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Pharmacy.Discharge;
using GreenLand.Application.Features.Pharmacy.Reconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The reconciliation and discharge rules on their own (spec §29, §30; HIS-095).</summary>
public class ReconciliationRuleTests
{
    [Fact]
    public void StoppingOrChangingAMedicineNeedsAReason_ContinuingDoesNot()
    {
        // "Why was this stopped at admission" is the question somebody asks at the next transition.
        Assert.True(ReconciliationRules.NeedsAReason(ReconciliationAction.Stop));
        Assert.True(ReconciliationRules.NeedsAReason(ReconciliationAction.Change));
        Assert.True(ReconciliationRules.NeedsAReason(ReconciliationAction.Substitute));
        Assert.True(ReconciliationRules.NeedsAReason(ReconciliationAction.Hold));

        Assert.False(ReconciliationRules.NeedsAReason(ReconciliationAction.Continue));
        Assert.False(ReconciliationRules.NeedsAReason(ReconciliationAction.New));
        Assert.False(ReconciliationRules.NeedsAReason(ReconciliationAction.NeedsClarification));
    }

    [Fact]
    public void AnUnknownClassificationBecomesAQuestion_NotASilentContinue()
    {
        Assert.Equal(ReconciliationAction.Continue, ReconciliationRules.FromClassification(MedicationReconciliationClassification.Continue));
        Assert.Equal(ReconciliationAction.Stop, ReconciliationRules.FromClassification(MedicationReconciliationClassification.Stop));
        Assert.Equal(ReconciliationAction.Change, ReconciliationRules.FromClassification(MedicationReconciliationClassification.Modify));
        Assert.Equal(ReconciliationAction.Hold, ReconciliationRules.FromClassification(MedicationReconciliationClassification.Hold));
        Assert.Equal(ReconciliationAction.Substitute, ReconciliationRules.FromClassification(MedicationReconciliationClassification.Replace));

        // The one that matters: nobody knowing is the discrepancy reconciliation exists to find.
        Assert.Equal(
            ReconciliationAction.NeedsClarification,
            ReconciliationRules.FromClassification(MedicationReconciliationClassification.Unknown));
    }

    [Fact]
    public void AHistoryNobodyCouldObtain_IsNeverHighConfidence()
    {
        var review = PharmacyReconciliationReview.Start(Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Admission);

        review.RecordHistory(
            MedicationHistorySource.NotObtained, MedicationHistoryConfidence.High, DateTimeOffset.UtcNow, Guid.NewGuid());

        Assert.Equal(MedicationHistoryConfidence.Low, review.HistoryConfidence);
    }

    [Fact]
    public void AReviewWithAnOpenDiscrepancy_CannotBeSignedOff()
    {
        var review = PharmacyReconciliationReview.Start(Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Admission);
        review.RecordHistory(
            MedicationHistorySource.PatientsOwnMedicines, MedicationHistoryConfidence.High, DateTimeOffset.UtcNow, Guid.NewGuid());

        var item = review.AddItem("Warfarin 5 mg", ReconciliationAction.NeedsClarification);

        // Signed off with a question still open, it reads downstream as "a pharmacist checked this".
        Assert.Throws<InvalidOperationException>(() => review.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow));

        item.Decide(ReconciliationAction.Continue, Guid.NewGuid(), DateTimeOffset.UtcNow);
        review.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyReconciliationStatus.Completed, review.Status);
    }

    [Fact]
    public void AReviewWithNoHistoryAndNoMedicines_IsNotAReconciliation()
    {
        var empty = PharmacyReconciliationReview.Start(Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Discharge);
        Assert.Throws<InvalidOperationException>(() => empty.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow));

        empty.RecordHistory(
            MedicationHistorySource.ReferralLetter, MedicationHistoryConfidence.Moderate, DateTimeOffset.UtcNow, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => empty.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ADecisionThatChangesSomething_NamesItsReason()
    {
        var review = PharmacyReconciliationReview.Start(Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Admission);
        var item = review.AddItem("Atenolol 50 mg", ReconciliationAction.Continue);

        Assert.Throws<ArgumentException>(() =>
            item.Decide(ReconciliationAction.Stop, Guid.NewGuid(), DateTimeOffset.UtcNow));

        item.Decide(ReconciliationAction.Stop, Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid());

        Assert.Equal(ReconciliationAction.Stop, item.Action);
    }
}

/// <summary>The discharge-readiness rule (spec §30; HIS-095).</summary>
public class DischargeStatusRuleTests
{
    [Fact]
    public void AnEmptyPlanIsNotReady()
    {
        // The failure this exists to prevent: "no medicines on the plan" is pharmacy not having
        // started, not the patient needing nothing.
        Assert.Equal(DischargeMedicationStatus.NotStarted, DischargeStatusRules.From(0, 0));
        Assert.False(DischargeStatusRules.AllowsDischarge(DischargeStatusRules.From(0, 0)));
    }

    [Fact]
    public void ThreeOfFourBaggedIsPartiallyReady_WhichIsNotReady()
    {
        Assert.Equal(DischargeMedicationStatus.InProgress, DischargeStatusRules.From(4, 0));
        Assert.Equal(DischargeMedicationStatus.PartiallyReady, DischargeStatusRules.From(4, 3));
        Assert.Equal(DischargeMedicationStatus.Ready, DischargeStatusRules.From(4, 4));

        Assert.False(DischargeStatusRules.AllowsDischarge(DischargeMedicationStatus.PartiallyReady));
        Assert.True(DischargeStatusRules.AllowsDischarge(DischargeMedicationStatus.Ready));
    }

    [Fact]
    public void TheStatusFollowsTheLines_AndSayingSoIsAnEvent()
    {
        var plan = PharmacyDischargePlan.Open(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var user = Guid.NewGuid();

        var first = plan.AddLine("Apixaban 5 mg", 56m, 28);
        var second = plan.AddLine("Bisoprolol 2.5 mg", 28m, 28);

        Assert.True(plan.Recompute(DateTimeOffset.UtcNow));
        Assert.Equal(DischargeMedicationStatus.InProgress, plan.Status);

        first.MarkSupplied(user, DateTimeOffset.UtcNow);
        plan.Recompute(DateTimeOffset.UtcNow);
        Assert.Equal(DischargeMedicationStatus.PartiallyReady, plan.Status);
        Assert.Null(plan.ReadyAt);

        second.MarkSupplied(user, DateTimeOffset.UtcNow);
        plan.Recompute(DateTimeOffset.UtcNow);
        Assert.Equal(DischargeMedicationStatus.Ready, plan.Status);
        Assert.NotNull(plan.ReadyAt);

        // Every move was announced; discharge planning reads these rather than asking pharmacy.
        var announced = plan.DomainEvents.OfType<DischargeMedicationStatusChangedDomainEvent>().ToList();
        Assert.Equal(3, announced.Count);
        Assert.Equal("Ready", announced[^1].Status);
        Assert.Equal(2, announced[^1].SuppliedCount);

        // A recompute that changes nothing announces nothing.
        Assert.False(plan.Recompute(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AMedicineAlreadyHandedOver_CannotBeTakenOffThePlan()
    {
        var plan = PharmacyDischargePlan.Open(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var line = plan.AddLine("Insulin glargine", 1m, 30);
        line.MarkSupplied(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => plan.RemoveLine(line));
    }

    [Fact]
    public void ALineWithNoQuantityIsNotALine()
    {
        var plan = PharmacyDischargePlan.Open(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => plan.AddLine("Paracetamol", 0m));
        Assert.Throws<ArgumentException>(() => plan.AddLine("Paracetamol", 10m, 0));
    }
}

/// <summary>The intake, the decisions and the discharge board against a real encounter (HIS-095).</summary>
public class PharmacyReconciliationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly FakeInboxGuard _inbox = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private MedicationReconciliationPharmacyIntakeHandler ReconciliationIntake() => new(_fixture.DbContext, _inbox);

    private DischargeSummaryPharmacyIntakeHandler DischargeIntake() => new(_fixture.DbContext, _inbox, _clock);

    private DecideReconciliationItemCommandHandler Decide() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    [Fact]
    public async Task TheEmrsDecisions_BecomeOneReview_AndReplayingThemChangesNothing()
    {
        var world = await BuildAsync();

        await RecordReconciliationAsync(world, world.WarfarinOrderId, MedicationReconciliationClassification.Continue);
        var unknown = await RecordReconciliationAsync(world, world.AtenololOrderId, MedicationReconciliationClassification.Unknown);

        await IntakeReconciliationAsync(unknown);

        _fixture.DbContext.ChangeTracker.Clear();

        var review = await _fixture.DbContext.PharmacyReconciliationReviews
            .Include(r => r.Items).SingleAsync();

        // Two medicines, one review — a second reconciliation on the same transition continues it.
        Assert.Equal(2, review.Items.Count);
        Assert.Equal(MedicationTransitionType.Admission, review.TransitionType);

        // The classification the prescriber could not give is a question, not a silent Continue.
        var atenolol = review.Items.Single(i => i.MedicationOrderId == world.AtenololOrderId);
        Assert.Equal(ReconciliationAction.NeedsClarification, atenolol.Action);
        Assert.True(atenolol.IsOpenDiscrepancy);

        var warfarin = review.Items.Single(i => i.MedicationOrderId == world.WarfarinOrderId);
        Assert.Equal(ReconciliationAction.Continue, warfarin.Action);
        Assert.Equal(world.WarfarinPharmacyOrderId, warfarin.PharmacyOrderId);
    }

    [Fact]
    public async Task MarkingAMedicineForTheDoctor_RaisesTheQuestionAgainstTheOrder()
    {
        var world = await BuildAsync();
        await RecordReconciliationAsync(world, world.WarfarinOrderId, MedicationReconciliationClassification.Continue);

        _fixture.DbContext.ChangeTracker.Clear();
        var itemId = await _fixture.DbContext.PharmacyReconciliationItems
            .Where(i => i.MedicationOrderId == world.WarfarinOrderId).Select(i => i.Id).SingleAsync();

        var result = await Decide().Handle(
            new DecideReconciliationItemCommand(
                itemId, ReconciliationAction.NeedsClarification, Question: "Is the home dose 5 mg or 2.5 mg?"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        var clarification = await _fixture.DbContext.PrescriberClarifications.AsNoTracking().SingleAsync();
        Assert.Equal(world.WarfarinPharmacyOrderId, clarification.PharmacyOrderId);
        Assert.Equal(world.PrescriberId, clarification.PrescriberUserId);
        Assert.Equal(ClarificationStatus.Open, clarification.Status);

        var item = await _fixture.DbContext.PharmacyReconciliationItems.AsNoTracking().SingleAsync(i => i.Id == itemId);
        Assert.Equal(clarification.Id, item.PrescriberClarificationId);
    }

    [Fact]
    public async Task AMedicinePharmacyNeverReceived_CannotCarryAPrescribersQuestion()
    {
        var world = await BuildAsync();

        // A home medicine the ward never sent to pharmacy: there is no order for a task to point at.
        await RecordReconciliationAsync(world, world.HomeOnlyOrderId, MedicationReconciliationClassification.Continue);

        _fixture.DbContext.ChangeTracker.Clear();
        var itemId = await _fixture.DbContext.PharmacyReconciliationItems
            .Where(i => i.MedicationOrderId == world.HomeOnlyOrderId).Select(i => i.Id).SingleAsync();

        var result = await Decide().Handle(
            new DecideReconciliationItemCommand(
                itemId, ReconciliationAction.NeedsClarification, Question: "Still taking this?"),
            CancellationToken.None);

        // Better an honest refusal than a question that reaches nobody.
        Assert.True(result.IsFailure);
        Assert.Equal("Reconciliation.NoPharmacyOrder", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.PrescriberClarifications.ToListAsync());
    }

    [Fact]
    public async Task TheWorklistPutsTheReviewWithUnansweredQuestionsFirst()
    {
        var world = await BuildAsync();
        await RecordReconciliationAsync(world, world.AtenololOrderId, MedicationReconciliationClassification.Unknown);

        _fixture.DbContext.ChangeTracker.Clear();

        var worklist = await new ReconciliationWorklistQueryHandler(_fixture.DbContext)
            .Handle(new ReconciliationWorklistQuery(), CancellationToken.None);

        Assert.True(worklist.IsSuccess, worklist.IsFailure ? worklist.FirstError.Message : null);
        var row = Assert.Single(worklist.Value);
        Assert.Equal(1, row.OpenDiscrepancyCount);
        Assert.Equal(world.PatientId, row.PatientId);
    }

    [Fact]
    public async Task ADischargeSummary_OpensAPlanThatIsNotStarted_AndSayingItAgainChangesNothing()
    {
        var world = await BuildAsync();
        var summaryId = await FinalizeDischargeSummaryAsync(world);

        await IntakeDischargeAsync(summaryId);
        await IntakeDischargeAsync(summaryId);

        _fixture.DbContext.ChangeTracker.Clear();

        var plan = await _fixture.DbContext.PharmacyDischargePlans.AsNoTracking().SingleAsync();

        // Discharge planning learns pharmacy has it before pharmacy has done anything about it.
        Assert.Equal(DischargeMedicationStatus.NotStarted, plan.Status);
        Assert.Equal(summaryId, plan.DischargeSummaryId);
    }

    [Fact]
    public async Task TheBoardSaysPartiallyReadyUntilTheLastMedicineIsBagged()
    {
        var world = await BuildAsync();
        await IntakeDischargeAsync(await FinalizeDischargeSummaryAsync(world));
        _fixture.DbContext.ChangeTracker.Clear();

        var planId = await _fixture.DbContext.PharmacyDischargePlans.Select(p => p.Id).SingleAsync();

        var add = new AddDischargeLineCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);

        var first = await add.Handle(
            new AddDischargeLineCommand(planId, "Apixaban 5 mg", 56m, 28, world.WarfarinOrderId), CancellationToken.None);
        var second = await add.Handle(
            new AddDischargeLineCommand(planId, "Bisoprolol 2.5 mg", 28m, 28), CancellationToken.None);

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        Assert.True(second.IsSuccess);

        var supply = new SupplyDischargeLineCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        var afterFirst = await supply.Handle(
            new SupplyDischargeLineCommand(first.Value, LabelPrinted: true), CancellationToken.None);

        Assert.True(afterFirst.IsSuccess, afterFirst.IsFailure ? afterFirst.FirstError.Message : null);
        Assert.Equal(DischargeMedicationStatus.PartiallyReady, afterFirst.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        var board = await new DischargeBoardQueryHandler(_fixture.DbContext)
            .Handle(new DischargeBoardQuery(), CancellationToken.None);

        var waiting = Assert.Single(board.Value);
        Assert.Equal(DischargeMedicationStatus.PartiallyReady, waiting.Status);
        Assert.False(waiting.AllowsDischarge);
        Assert.Equal(2, waiting.LineCount);
        Assert.Equal(1, waiting.SuppliedCount);
        Assert.Equal(world.WardId, waiting.WardId);

        var afterSecond = await supply.Handle(new SupplyDischargeLineCommand(second.Value), CancellationToken.None);

        Assert.Equal(DischargeMedicationStatus.Ready, afterSecond.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        // The board is what a ward looks at, so a ready patient falls off it.
        var afterwards = await new DischargeBoardQueryHandler(_fixture.DbContext)
            .Handle(new DischargeBoardQuery(), CancellationToken.None);

        Assert.Empty(afterwards.Value);

        var all = await new DischargePlanQueryHandler(_fixture.DbContext)
            .Handle(new DischargePlanQuery(PatientId: world.PatientId), CancellationToken.None);

        var plan = Assert.Single(all.Value);
        Assert.True(plan.AllowsDischarge);
        Assert.NotNull(plan.ReadyAt);
        Assert.NotNull(plan.Lines.Single(l => l.Id == first.Value).LabelPrintedAt);
    }

    // ---- Fixture -----------------------------------------------------------------------------------

    private sealed record World(
        Guid PatientId,
        Guid EncounterId,
        Guid WardId,
        Guid PrescriberId,
        Guid WarfarinOrderId,
        Guid WarfarinPharmacyOrderId,
        Guid AtenololOrderId,
        Guid HomeOnlyOrderId);

    private async Task<Guid> RecordReconciliationAsync(
        World world, Guid medicationOrderId, MedicationReconciliationClassification classification)
    {
        var row = MedicationReconciliation.Create(
            world.PatientId, world.EncounterId, medicationOrderId, MedicationTransitionType.Admission,
            classification, world.PrescriberId, _clock.UtcNow);

        _fixture.DbContext.MedicationReconciliations.Add(row);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await IntakeReconciliationAsync(row.Id);

        return row.Id;
    }

    private async Task IntakeReconciliationAsync(Guid reconciliationId)
    {
        await ReconciliationIntake().Handle(
            new DomainEventNotification<MedicationReconciliationPerformedDomainEvent>(
                new MedicationReconciliationPerformedDomainEvent(
                    reconciliationId, Guid.NewGuid(), MedicationTransitionType.Admission,
                    MedicationReconciliationClassification.Continue)),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task IntakeDischargeAsync(Guid summaryId)
    {
        await DischargeIntake().Handle(
            new DomainEventNotification<DischargeSummaryFinalizedDomainEvent>(
                new DischargeSummaryFinalizedDomainEvent(summaryId, Guid.NewGuid())),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> FinalizeDischargeSummaryAsync(World world)
    {
        var summary = DischargeSummary.Create(world.PatientId, world.EncounterId, world.PrescriberId, _clock.UtcNow);
        _fixture.DbContext.DischargeSummaries.Add(summary);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return summary.Id;
    }

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create(
            "prescriber", "hash", PersonName.Create("Dr", "Who"), ContactInfo.Create("prescriber@example.test"));
        db.AppUsers.AddRange(pharmacist, prescriber);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1955, 3, 2), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-3), providerId: prescriber.Id);
        db.Encounters.Add(encounter);

        var ward = Ward.Create("WB", "Ward B");
        db.Wards.Add(ward);
        var room = Room.Create(ward.Id, "R2");
        db.Rooms.Add(room);
        var bed = Bed.Create(room.Id, "B-02");
        db.Beds.Add(bed);
        await db.SaveChangesAsync();

        db.Admissions.Add(Admission.Create(
            patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, prescriber.Id,
            ward.Id, room.Id, bed.Id, _clock.UtcNow.AddDays(-3), encounter.Id));

        var warfarin = await MedicationOrderAsync(patient.Id, encounter.Id, prescriber.Id, "Warfarin", "5 mg");
        var atenolol = await MedicationOrderAsync(patient.Id, encounter.Id, prescriber.Id, "Atenolol", "50 mg");
        var homeOnly = await MedicationOrderAsync(patient.Id, encounter.Id, prescriber.Id, "Glucosamine", "500 mg");

        var concept = MedicationConcept.Create("WARF-5", "Warfarin 5 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        await db.SaveChangesAsync();

        // Warfarin and atenolol reached pharmacy; the home supplement never did.
        var warfarinOrder = PharmacyOrder.Create(
            warfarin, patient.Id, encounter.Id, "Warfarin 5 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddDays(-3), concept.Id);
        db.PharmacyOrders.Add(warfarinOrder);

        db.PharmacyOrders.Add(PharmacyOrder.Create(
            atenolol, patient.Id, encounter.Id, "Atenolol 50 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddDays(-3), concept.Id));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            patient.Id, encounter.Id, ward.Id, prescriber.Id,
            warfarin, warfarinOrder.Id, atenolol, homeOnly);
    }

    private async Task<Guid> MedicationOrderAsync(
        Guid patientId, Guid encounterId, Guid prescriberId, string name, string dose)
    {
        var order = MedicationOrder.Create(
            patientId, encounterId, name, dose, MedicationRoute.Oral, "OD",
            new DateOnly(2026, 6, 1), prescriberId, MedicationSource.Inpatient);

        _fixture.DbContext.MedicationOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();

        return order.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
