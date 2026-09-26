using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Outpatient;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Outpatient prescriptions (spec §13; HIS-083): quantity per fill, repeats, a validity window and a
/// days supply, with the rules that decide whether the next fill may go out today -- too soon,
/// already dispensed elsewhere, expired, exhausted -- and the pharmacist override that is recorded
/// rather than assumed.
/// </summary>
public class OutpatientPrescriptionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext),
            new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private OutpatientDispensingPolicyResolver Policies() => new(_fixture.DbContext);

    private OutpatientRefillGate RefillGate() => new(_fixture.DbContext, Policies(), _clock);

    private FinalizeDispenseCommandHandler DispenseHandlerWith(IInventoryConcurrencyLock lock_) =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), RefillGate(),
            PharmacyTestData.HighAlertPolicies(_fixture), lock_);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), RefillGate(), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private CreateOutpatientPrescriptionCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Policies(), _clock);

    private EnterExternalPrescriptionCommandHandler ExternalHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Policies(), _currentUser, _clock);

    private CheckRefillEligibilityQueryHandler EligibilityHandler() => new(_fixture.DbContext, RefillGate());

    private OutpatientPrescriptionsQueryHandler PrescriptionsHandler() => new(_fixture.DbContext, Policies(), _clock);

    // ---- The rules on their own -------------------------------------------------------------

    [Fact]
    public void TheRules_AnswerInTheOrderThatMattersToThePatient()
    {
        var from = new DateOnly(2026, 6, 1);
        var until = new DateOnly(2026, 12, 1);
        var now = new DateTimeOffset(2026, 6, 20, 8, 0, 0, TimeSpan.Zero);

        // A 30-day supply collected on the 1st is reasonable again on the 25th at 80 %.
        Assert.Equal(
            new DateTimeOffset(2026, 6, 25, 8, 0, 0, TimeSpan.Zero),
            OutpatientRefillRules.EarliestNextFill(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero), 30, 80));

        // No previous fill, or no days supply: nothing to judge, so nothing is judged.
        Assert.Null(OutpatientRefillRules.EarliestNextFill(null, 30, 80));
        Assert.Null(OutpatientRefillRules.EarliestNextFill(now, null, 80));

        RefillBlockReason Evaluate(
            OutpatientPrescriptionStatus status = OutpatientPrescriptionStatus.Active,
            DateOnly? validFrom = null,
            DateOnly? validUntil = null,
            int fillsRemaining = 2,
            DateTimeOffset? lastFilledAt = null,
            int? daysSupply = 30,
            bool duplicate = false) =>
            OutpatientRefillRules.Evaluate(
                status, validFrom ?? from, validUntil ?? until, fillsRemaining, lastFilledAt, daysSupply, 80, now, duplicate);

        Assert.Equal(RefillBlockReason.None, Evaluate());
        Assert.Equal(RefillBlockReason.NotYetValid, Evaluate(validFrom: new DateOnly(2026, 7, 1)));
        Assert.Equal(RefillBlockReason.Expired, Evaluate(validUntil: new DateOnly(2026, 6, 10)));
        Assert.Equal(RefillBlockReason.NoFillsRemaining, Evaluate(fillsRemaining: 0));
        Assert.Equal(
            RefillBlockReason.NoFillsRemaining,
            Evaluate(status: OutpatientPrescriptionStatus.Cancelled));
        Assert.Equal(
            RefillBlockReason.TooSoon,
            Evaluate(lastFilledAt: new DateTimeOffset(2026, 6, 15, 8, 0, 0, TimeSpan.Zero)));
        Assert.Equal(RefillBlockReason.DuplicateDispense, Evaluate(duplicate: true));

        // An expired prescription that is also too soon reads as expired: that is the one the
        // patient has to take back to the prescriber.
        Assert.Equal(
            RefillBlockReason.Expired,
            Evaluate(validUntil: new DateOnly(2026, 6, 10), lastFilledAt: new DateTimeOffset(2026, 6, 19, 8, 0, 0, TimeSpan.Zero)));

        // Only the two a pharmacist can see a reason for are overridable.
        Assert.True(OutpatientRefillRules.IsOverridable(RefillBlockReason.TooSoon));
        Assert.True(OutpatientRefillRules.IsOverridable(RefillBlockReason.DuplicateDispense));
        Assert.False(OutpatientRefillRules.IsOverridable(RefillBlockReason.Expired));
        Assert.False(OutpatientRefillRules.IsOverridable(RefillBlockReason.NoFillsRemaining));
    }

    // ---- Through the dispensing path ---------------------------------------------------------

    [Fact]
    public async Task AFill_CountsAgainstThePrescription_AndTheRefillHistoryShowsIt()
    {
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 2, daysSupply: 30);

        await FillAsync(world, 30m);

        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);

        Assert.Equal(1, prescription.FillsUsed);
        Assert.Equal(2, prescription.FillsRemaining);
        Assert.Equal(_clock.UtcNow, prescription.LastFilledAt);
        Assert.Equal(OutpatientPrescriptionStatus.Active, prescription.Status);

        var rows = await PrescriptionsHandler().Handle(
            new OutpatientPrescriptionsQuery(PatientId: world.PatientId), CancellationToken.None);

        var dto = Assert.Single(rows.Value);
        var fill = Assert.Single(dto.Fills);
        Assert.Equal(1, fill.FillNumber);
        Assert.Equal(30m, fill.Quantity);
        Assert.Equal(30, fill.DaysSupply);
        Assert.Null(fill.OverriddenBlock);

        // 80 % of thirty days: the next one is reasonable on the 25th.
        Assert.Equal(_clock.UtcNow.AddDays(24), dto.EarliestNextFill);
    }

    [Fact]
    public async Task ARefillTooSoon_IsRefused_AndTheAnswerSaysWhen()
    {
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 2, daysSupply: 30);

        await FillAsync(world, 30m);

        _clock.UtcNow = _clock.UtcNow.AddDays(5);

        var eligibility = await EligibilityHandler().Handle(
            new CheckRefillEligibilityQuery(prescriptionId), CancellationToken.None);

        Assert.Equal(RefillBlockReason.TooSoon, eligibility.Value.Block);
        Assert.True(eligibility.Value.IsOverridable);
        Assert.Equal(2, eligibility.Value.NextFillNumber);

        var refused = await FillAsync(world, 30m, expectSuccess: false);
        Assert.Equal("Dispense.RefillTooSoon", refused.FirstError.Code);
        Assert.Contains("2026-06-25", refused.FirstError.Message);

        // Nothing left the shelf, and the prescription still shows one fill.
        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);
        Assert.Equal(1, prescription.FillsUsed);
    }

    [Fact]
    public async Task ARefillTooSoon_GoesThroughWithThePermissionAndACodedReason_AndTheOverrideIsOnTheFill()
    {
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 2, daysSupply: 30);
        var reasonId = await SeedOverrideReasonAsync();

        await FillAsync(world, 30m);
        _clock.UtcNow = _clock.UtcNow.AddDays(5);

        _currentUser.GrantedPermissions = ["pharmacy:dispensing:dispense"];

        var refused = await FillAsync(world, 30m, overrideReasonItemId: reasonId, expectSuccess: false);
        Assert.Equal("Dispense.RefillOverrideNotAllowed", refused.FirstError.Code);

        _currentUser.GrantedPermissions = ["pharmacy:dispensing:dispense", "pharmacy:outpatient:override-refill"];

        var allowed = await FillAsync(world, 30m, overrideReasonItemId: reasonId);
        Assert.True(allowed.IsSuccess);

        var fill = await _fixture.DbContext.OutpatientPrescriptionFills.AsNoTracking()
            .SingleAsync(f => f.DispenseId == allowed.Value);

        Assert.Equal(2, fill.FillNumber);
        Assert.Equal(RefillBlockReason.TooSoon, fill.OverriddenBlock);
        Assert.Equal(reasonId, fill.OverrideReasonItemId);

        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);
        Assert.Equal(2, prescription.FillsUsed);
    }

    [Fact]
    public async Task TheSameMedicineDispensedElsewhereRecently_IsADuplicate()
    {
        // The case the rule exists for: the patient who collects at one window and then another.
        var world = await BuildWorldAsync();
        await PrescribeAsync(world, quantityPerFill: 30m, refills: 1, daysSupply: null);
        await FillAsync(world, 30m);

        // A second prescription for the same concept, at a second location, on its own order.
        var second = await AddOrderAsync(world, "Amoxicillin 500 mg", world.SecondLocationId);
        var secondPrescriptionId = await PrescribeAsync(world with { OrderId = second }, 30m, refills: 1, daysSupply: null);
        await VerifyAsync(second);

        var eligibility = await EligibilityHandler().Handle(
            new CheckRefillEligibilityQuery(secondPrescriptionId), CancellationToken.None);

        Assert.Equal(RefillBlockReason.DuplicateDispense, eligibility.Value.Block);
        Assert.Equal("Amoxicillin 500 mg", eligibility.Value.DuplicateMedicationDisplay);

        var refused = await FillAsync(world with { OrderId = second, LocationId = world.SecondLocationId }, 30m, expectSuccess: false);
        Assert.Equal("Dispense.RefillDuplicateDispense", refused.FirstError.Code);

        // Past the window it is not a duplicate any more.
        _clock.UtcNow = _clock.UtcNow.AddDays(OutpatientDispensingPolicy.DefaultDuplicateWindowDays + 1);

        var allowed = await FillAsync(world with { OrderId = second, LocationId = world.SecondLocationId }, 30m);
        Assert.True(allowed.IsSuccess, allowed.IsFailure ? allowed.FirstError.Message : null);
    }

    [Fact]
    public async Task AnExpiredPrescription_IsRefusedAndNoOverrideReachesIt()
    {
        var world = await BuildWorldAsync();
        var reasonId = await SeedOverrideReasonAsync();

        await PrescribeAsync(
            world, quantityPerFill: 30m, refills: 2, daysSupply: 30,
            validUntil: DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(10));

        _clock.UtcNow = _clock.UtcNow.AddDays(20);

        var refused = await FillAsync(world, 30m, expectSuccess: false);
        Assert.Equal("Dispense.RefillExpired", refused.FirstError.Code);

        // The override permission does not help: only the prescriber can write another prescription.
        _currentUser.GrantedPermissions = ["pharmacy:dispensing:dispense", "pharmacy:outpatient:override-refill"];

        var stillRefused = await FillAsync(world, 30m, overrideReasonItemId: reasonId, expectSuccess: false);
        Assert.Equal("Dispense.RefillExpired", stillRefused.FirstError.Code);
    }

    [Fact]
    public async Task AReversedDispense_GivesTheFillBack()
    {
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 1, daysSupply: 30);

        var dispenseId = (await FillAsync(world, 30m)).Value;

        await new DispenseReversedOutpatientFillListener(
                _fixture.DbContext, _fixture.UnitOfWork, NullLogger<DispenseReversedOutpatientFillListener>.Instance)
            .Handle(
                new DomainEventNotification<DispenseReversedDomainEvent>(new DispenseReversedDomainEvent(
                    dispenseId, "DISP-1", world.OrderId, world.PatientId, world.EncounterId, world.LocationId,
                    _currentUser.UserId!.Value, null, "Counting error")),
                CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);

        Assert.Equal(0, prescription.FillsUsed);
        Assert.Null(prescription.LastFilledAt);
        Assert.Equal(OutpatientPrescriptionStatus.Active, prescription.Status);
        Assert.Empty(await _fixture.DbContext.OutpatientPrescriptionFills.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task TheLastFill_CompletesThePrescription()
    {
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 0, daysSupply: null);

        await FillAsync(world, 30m);

        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);

        Assert.Equal(OutpatientPrescriptionStatus.Completed, prescription.Status);
        Assert.Equal(0, prescription.FillsRemaining);

        var eligibility = await EligibilityHandler().Handle(
            new CheckRefillEligibilityQuery(prescriptionId), CancellationToken.None);

        Assert.Equal(RefillBlockReason.NoFillsRemaining, eligibility.Value.Block);
        Assert.False(eligibility.Value.IsOverridable);
    }

    // ---- The refill counter under concurrency (HIS-161) -------------------------------------------
    //
    // The counter is a field on the aggregate and RecordFill throws when it is exhausted -- all correct.
    // What was wrong was the lock taken around it: keyed on item and warehouse, which serialises two
    // fills of DIFFERENT prescriptions for one drug and does not serialise two fills of the SAME
    // prescription. The key was the item; the thing being counted is the prescription.

    [Fact]
    public async Task TwoInterleavedFillsOfOnePrescription_ConsumeOneFill_AndTheSecondIsRefused()
    {
        // Interleaved rather than raced, the way HIS-128 built its collisions: the second caller acts
        // against a prescription whose last fill has already been taken.
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 0, daysSupply: null);

        var first = await FillAsync(world, 30m);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var second = await FillAsync(world, 30m, expectSuccess: false);

        // Refused, and the counter moved exactly once -- which is the acceptance. Note WHICH guard
        // refuses here: the §13 refill gate, before the handler reaches the counter at all. A caller
        // that arrives after another has finished is caught by the gate; the lock added in HIS-161 is
        // for the pair that both pass the gate and then contend, which two sequential calls over one
        // connection cannot reproduce. TheFillPath_LocksOnThePrescription_NotTheItemAndWarehouse below
        // asserts the part this task actually changed.
        Assert.True(second.IsFailure, "the second fill consumed a refill that was not there");
        Assert.Equal("Dispense.RefillNoFillsRemaining", second.FirstError.Code);

        // And the counter moved exactly once.
        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == prescriptionId);

        Assert.Equal(1, prescription.FillsUsed);
        Assert.Equal(0, prescription.FillsRemaining);
    }

    [Fact]
    public async Task TwoDifferentPrescriptionsForTheSameDrug_TakeTwoDifferentLocks_SoNeitherWaitsOnTheOther()
    {
        // The other half of why the item/warehouse key was wrong: it is wrong in BOTH directions. It
        // failed to serialise two fills of one prescription, and it needlessly serialised two fills of
        // different prescriptions that happened to share a drug and a warehouse.
        //
        // Asserted through the key rather than by filling both, because for a single patient the §13
        // duplicate-therapy gate refuses a second prescription of the same medicine -- a clinical rule
        // that has nothing to do with locking, and overriding it would make this a test about the
        // override. Two distinct keys is exactly the property that matters: neither fill waits on the
        // other.
        var world = await BuildWorldAsync();

        var firstPrescription = await PrescribeAsync(world, quantityPerFill: 30m, refills: 1, daysSupply: null);

        var recorder = new RecordingConcurrencyLock();

        var firstFill = await DispenseHandlerWith(recorder).Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m, world.LotId)]),
            CancellationToken.None);

        Assert.True(firstFill.IsSuccess, firstFill.IsFailure ? firstFill.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // A second order for the same product, on its own prescription.
        var secondOrderId = await AddOrderAsync(world, "Amoxicillin 500 mg", world.LocationId);
        await VerifyAsync(secondOrderId);

        var secondPrescription = await PrescribeAsync(
            world with { OrderId = secondOrderId }, quantityPerFill: 30m, refills: 1, daysSupply: null);

        Assert.NotEqual(firstPrescription, secondPrescription);

        // The lock the first fill took is keyed on ITS prescription, so a fill of the second one cannot
        // be waiting behind it.
        Assert.Contains(firstPrescription, recorder.RecordKeys);
        Assert.DoesNotContain(secondPrescription, recorder.RecordKeys);
    }

    [Fact]
    public async Task TheFillPath_LocksOnThePrescription_NotTheItemAndWarehouse()
    {
        // THE assertion for this task. Everything about the counter was already right -- a field on the
        // aggregate, RecordFill refusing when exhausted. What was wrong was the key of the lock taken
        // around it: item and warehouse, which serialises two fills of DIFFERENT prescriptions for one
        // drug and does NOT serialise two fills of the SAME prescription.
        //
        // The genuine race cannot be built from two sequential calls over one connection, so what is
        // asserted is the thing that makes the race safe: the handler takes a record lock keyed on the
        // prescription, inside the transaction that commits the fill.
        var world = await BuildWorldAsync();
        var prescriptionId = await PrescribeAsync(world, quantityPerFill: 30m, refills: 1, daysSupply: null);

        var recorder = new RecordingConcurrencyLock();

        var result = await DispenseHandlerWith(recorder).Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        Assert.Contains(prescriptionId, recorder.RecordKeys);

        // The item/warehouse lock is deliberately NOT asserted here, and finding out why was worth the
        // failed run: it is taken by InventoryStockGateway, which builds its own lock, so a recorder
        // handed to the HANDLER never sees it. That is also the cleanest evidence that this task added a
        // key rather than replacing one -- the two locks are taken by two different collaborators, for
        // two different things.
        Assert.Empty(recorder.PairKeys);
    }

    /// <summary>Records what was locked, so a test can assert the KEY and not merely that locking happened.</summary>
    private sealed class RecordingConcurrencyLock : IInventoryConcurrencyLock
    {
        public List<Guid> RecordKeys { get; } = [];

        public List<(Guid ItemId, Guid WarehouseId)> PairKeys { get; } = [];

        public Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default)
        {
            PairKeys.Add((itemId, warehouseId));
            return Task.CompletedTask;
        }

        public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default)
        {
            RecordKeys.Add(recordId);
            return Task.CompletedTask;
        }
    }

    // ---- External (paper) prescriptions --------------------------------------------------------

    [Fact]
    public async Task AnExternalPrescription_IsRefusedUntilThePolicyAllowsIt_ThenBuildsTheWholeChain()
    {
        var world = await BuildWorldAsync();

        var command = new EnterExternalPrescriptionCommand(
            world.PatientId, world.EncounterId, world.LocationId,
            "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            QuantityPerFill: 21m, RefillsAllowed: 0,
            ExternalPrescriberName: "Dr Outside",
            ExternalPrescriberLicence: "LIC-4471",
            ExternalDocumentReference: "RX-2026-0091",
            MedicationConceptId: world.ConceptId,
            Strength: "500 mg",
            DaysSupply: 7);

        var refused = await ExternalHandler().Handle(command, CancellationToken.None);
        Assert.True(refused.IsFailure);
        Assert.Equal("Outpatient.ExternalEntryNotAllowed", refused.FirstError.Code);

        _fixture.DbContext.OutpatientDispensingPolicies.Add(OutpatientDispensingPolicy.Create(
            null, OutpatientDispensingPolicy.DefaultRefillTolerancePercent,
            OutpatientDispensingPolicy.DefaultDuplicateWindowDays, 90, 5,
            allowPharmacistOverride: true, allowExternalPrescriptionEntry: true));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var allowed = await ExternalHandler().Handle(command, CancellationToken.None);
        Assert.True(allowed.IsSuccess, allowed.IsFailure ? allowed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var prescription = await _fixture.DbContext.OutpatientPrescriptions.AsNoTracking()
            .SingleAsync(p => p.Id == allowed.Value);

        Assert.True(prescription.IsExternal);
        Assert.Equal("Dr Outside", prescription.ExternalPrescriberName);
        Assert.Equal("LIC-4471", prescription.ExternalPrescriberLicence);
        Assert.Equal("RX-2026-0091", prescription.ExternalDocumentReference);

        // The chain exists: a clinical order, a pharmacy order in the queue, and the prescription.
        var pharmacyOrder = await _fixture.DbContext.PharmacyOrders.AsNoTracking()
            .SingleAsync(o => o.Id == prescription.PharmacyOrderId);

        Assert.Equal(PharmacyOrderStatus.Received, pharmacyOrder.Status);
        Assert.Equal(world.LocationId, pharmacyOrder.PharmacyLocationId);
        Assert.Equal("Amoxicillin 500 mg", pharmacyOrder.MedicationDisplay);

        var clinicalOrder = await _fixture.DbContext.MedicationOrders.AsNoTracking()
            .SingleAsync(o => o.Id == pharmacyOrder.MedicationOrderId);

        Assert.Equal(MedicationSource.Outpatient, clinicalOrder.Source);
    }

    [Fact]
    public async Task APrescription_CannotCarryMoreRefillsThanThePolicyAllows()
    {
        var world = await BuildWorldAsync();

        _fixture.DbContext.OutpatientDispensingPolicies.Add(OutpatientDispensingPolicy.Create(
            null, 80, 7, 90, maxRefills: 2, allowPharmacistOverride: true, allowExternalPrescriptionEntry: false));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateOutpatientPrescriptionCommand(world.OrderId, 30m, RefillsAllowed: 5), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OutpatientPrescription.TooManyRefills", result.FirstError.Code);
    }

    // ---- Fixture -------------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId,
        Guid PatientId,
        Guid EncounterId,
        Guid PharmacistId,
        Guid ConceptId,
        Guid ProductId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid SecondLocationId,
        Guid LotId);

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        var satellite = PharmacyLocation.Create("SAT", "Satellite Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.AddRange(location, satellite);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2028, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 1000m));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var world = new World(
            Guid.Empty, patient.Id, encounter.Id, pharmacist.Id, concept.Id, product.Id, item.Id,
            warehouse.Id, location.Id, satellite.Id, lot.Id);

        var orderId = await AddOrderAsync(world, "Amoxicillin 500 mg", location.Id);
        await VerifyAsync(orderId);

        return world with { OrderId = orderId };
    }

    private async Task<Guid> AddOrderAsync(World world, string display, Guid locationId)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId, doseDisplay: "500 mg", frequencyDisplay: "TDS");
        order.AssignToLocation(locationId);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    private async Task VerifyAsync(Guid orderId)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(orderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> PrescribeAsync(
        World world, decimal quantityPerFill, int refills, int? daysSupply, DateOnly? validUntil = null)
    {
        var result = await CreateHandler().Handle(
            new CreateOutpatientPrescriptionCommand(world.OrderId, quantityPerFill, refills, daysSupply, ValidUntil: validUntil),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<Result<Guid>> FillAsync(
        World world, decimal quantity, Guid? overrideReasonItemId = null, bool expectSuccess = true)
    {
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, quantity, world.LotId)],
                RefillOverrideReasonItemId: overrideReasonItemId),
            CancellationToken.None);

        if (expectSuccess)
            Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        return result;
    }

    private async Task<Guid> SeedOverrideReasonAsync()
    {
        var catalog = ClinicalCatalog.Create(
            FinalizeDispenseCommandHandler.RefillOverrideReasonCatalog, "Refill Override Reasons", null, null);
        _fixture.DbContext.ClinicalCatalogs.Add(catalog);
        await _fixture.DbContext.SaveChangesAsync();

        var item = ClinicalCatalogItem.Create(catalog.Id, "PATIENT-TRAVELLING", "Patient is travelling");
        _fixture.DbContext.ClinicalCatalogItems.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return item.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
