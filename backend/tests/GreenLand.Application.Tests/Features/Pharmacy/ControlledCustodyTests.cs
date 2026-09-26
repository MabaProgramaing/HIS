using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Controlled-drug custody completion (spec §22, §47; HIS-090): who may touch what and where, the
/// destruction chain from shelf to certificate, corrections that never edit, and the audit of who
/// read or exported the register.
/// </summary>
public class ControlledCustodyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private ControlledDrugRegistrar Registrar() => new(_fixture.DbContext);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext),
            new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext),
            new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), Registrar(),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock),
            PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private CollectForDestructionCommandHandler CollectHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Gateway());

    private DestroyControlledStockCommandHandler DestroyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Gateway());

    // ---- The custody matrix -----------------------------------------------------------------------

    [Fact]
    public async Task AnEmptyMatrixAuthorizesEveryone_SoTheFeatureDoesNotLockTheCupboardOnDeployment()
    {
        var world = await BuildAsync();

        Assert.False(await ControlledAuthorizationGate.IsConfiguredAsync(_fixture.DbContext, CancellationToken.None));

        var dispensed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 2m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(dispensed.IsSuccess, dispensed.IsFailure ? dispensed.FirstError.Message : null);
    }

    [Fact]
    public async Task OnceTheMatrixIsFilledIn_AnUnauthorizedRoleIsRefused_AndAnAuthorizedOneIsNot()
    {
        var world = await BuildAsync();

        // Somebody grants a role this pharmacist does not hold. From that moment the matrix binds.
        var otherRole = Role.Create("Night Porter", "Moves boxes, touches no controlled drug.");
        _fixture.DbContext.Roles.Add(otherRole);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.ControlledAuthorizations.Add(ControlledAuthorization.Create(
            otherRole.Id, new DateOnly(2026, 1, 1), world.LocationId, world.ScheduleItemId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 2m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("ControlledAuthorization.NotAuthorized", refused.FirstError.Code);

        // Nothing was posted: the issue and its register entry are one decision.
        Assert.Empty(await _fixture.DbContext.ControlledDrugRegisterEntries
            .Where(e => e.EntryType == ControlledRegisterEntryType.IssueToPatient).ToListAsync());

        // Give the pharmacist's own role the authorization and the same dispense goes through.
        var pharmacistRole = Role.Create("Controlled Pharmacist", "Authorized for the controlled cupboard.");
        _fixture.DbContext.Roles.Add(pharmacistRole);
        await _fixture.DbContext.SaveChangesAsync();

        var pharmacist = await _fixture.DbContext.AppUsers.Include(u => u.Roles)
            .SingleAsync(u => u.Id == _currentUser.UserId);
        pharmacist.AssignRole(pharmacistRole);

        _fixture.DbContext.ControlledAuthorizations.Add(ControlledAuthorization.Create(
            pharmacistRole.Id, new DateOnly(2026, 1, 1), world.LocationId, world.ScheduleItemId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var allowed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 2m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(allowed.IsSuccess, allowed.IsFailure ? allowed.FirstError.Message : null);
    }

    [Fact]
    public void AnAuthorizationCoversOnlyWhatItSays()
    {
        var location = Guid.NewGuid();
        var schedule = Guid.NewGuid();
        var role = Guid.NewGuid();

        var scoped = ControlledAuthorization.Create(role, new DateOnly(2026, 1, 1), location, schedule, new DateOnly(2026, 6, 30));

        Assert.True(scoped.Covers(location, schedule, new DateOnly(2026, 6, 1)));

        // Another location, another schedule, or a date past the end: none of them.
        Assert.False(scoped.Covers(Guid.NewGuid(), schedule, new DateOnly(2026, 6, 1)));
        Assert.False(scoped.Covers(location, Guid.NewGuid(), new DateOnly(2026, 6, 1)));
        Assert.False(scoped.Covers(location, schedule, new DateOnly(2026, 7, 1)));
        Assert.False(scoped.Covers(location, schedule, new DateOnly(2025, 12, 31)));

        // The enterprise-wide grant a small hospital uses.
        var everywhere = ControlledAuthorization.Create(role, new DateOnly(2026, 1, 1));
        Assert.True(everywhere.Covers(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1)));

        // Withdrawn is not a delete, and stops covering immediately.
        everywhere.Withdraw();
        Assert.False(everywhere.Covers(location, schedule, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void AnAuthorizationCannotEndBeforeItStarts()
    {
        Assert.Throws<ArgumentException>(() => ControlledAuthorization.Create(
            Guid.NewGuid(), new DateOnly(2026, 6, 1), effectiveTo: new DateOnly(2026, 5, 1)));
    }

    // ---- The destruction chain ----------------------------------------------------------------------

    [Fact]
    public async Task TheDestructionChain_RunsShelfToCertificate_AndTakesTwoDifferentWitnesses()
    {
        var world = await BuildAsync();

        var collected = await CollectHandler().Handle(
            new CollectForDestructionCommand(
                world.LocationId, world.ProductId, 5m, world.WitnessId, world.WasteReasonId, world.LotId,
                "Expired stock from the cupboard"),
            CancellationToken.None);

        Assert.True(collected.IsSuccess, collected.IsFailure ? collected.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // The quantity left dispensable stock the moment it left the shelf, and the register says so
        // as a transfer out -- nothing has been destroyed yet.
        var out_ = await _fixture.DbContext.ControlledDrugRegisterEntries
            .SingleAsync(e => e.EntryType == ControlledRegisterEntryType.TransferOut);
        Assert.Equal(5m, out_.Quantity);
        Assert.Equal(world.WitnessId, out_.WitnessUserId);

        var held = await new HoldForDestructionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new HoldForDestructionCommand(collected.Value, "Safe 2, shelf B"), CancellationToken.None);

        Assert.True(held.IsSuccess, held.IsFailure ? held.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // The person who collected it cannot also be the one who says they watched it destroyed.
        var selfWitnessed = await DestroyHandler().Handle(
            new DestroyControlledStockCommand(collected.Value, _currentUser.UserId!.Value, world.MethodItemId, "CERT-1"),
            CancellationToken.None);

        Assert.True(selfWitnessed.IsFailure);
        Assert.Equal("ControlledDestruction.WitnessIsCollector", selfWitnessed.FirstError.Code);

        // Nor can the person who watched it leave the shelf (HIS-151). This assertion is the reason this
        // test's name was previously untrue: it passed world.WitnessId -- the COLLECTION witness -- as the
        // destruction witness below, so "two different witnesses" was one person signing both ends.
        var sameWitnessTwice = await DestroyHandler().Handle(
            new DestroyControlledStockCommand(collected.Value, world.WitnessId, world.MethodItemId, "CERT-1"),
            CancellationToken.None);

        Assert.True(sameWitnessTwice.IsFailure);
        Assert.Equal("ControlledDestruction.WitnessIsCollectionWitness", sameWitnessTwice.FirstError.Code);

        var destroyed = await DestroyHandler().Handle(
            new DestroyControlledStockCommand(collected.Value, world.SecondWitnessId, world.MethodItemId, "CERT-2026-014"),
            CancellationToken.None);

        Assert.True(destroyed.IsSuccess, destroyed.IsFailure ? destroyed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var record = await _fixture.DbContext.ControlledDestructions.SingleAsync();
        Assert.Equal(ControlledDestructionStatus.Destroyed, record.Status);
        Assert.Equal("Safe 2, shelf B", record.DestructionStoreReference);
        Assert.Equal("CERT-2026-014", record.CertificateReference);
        Assert.Equal(world.MethodItemId, record.MethodItemId);
        Assert.True(record.IsWitnessedEndToEnd);

        var destruction = await _fixture.DbContext.ControlledDrugRegisterEntries
            .SingleAsync(e => e.EntryType == ControlledRegisterEntryType.Destruction);
        Assert.Equal(5m, destruction.Quantity);
        Assert.Contains("CERT-2026-014", destruction.Notes);

        // Destroyed once, destroyed for good.
        var again = await DestroyHandler().Handle(
            new DestroyControlledStockCommand(record.Id, world.SecondWitnessId, world.MethodItemId, "CERT-2"),
            CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("ControlledDestruction.WrongStatus", again.FirstError.Code);
    }

    [Fact]
    public void AWitnessIsNeverThePersonSigningForTheSameStep()
    {
        var someone = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => ControlledDestruction.Collect(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, DateTimeOffset.UtcNow, someone, someone));
    }

    // ---- Corrections never edit ---------------------------------------------------------------------

    [Fact]
    public void AFinalizedEntryIsCorrectedWithAReversalThatNamesTheOriginal()
    {
        var original = ControlledDrugRegisterEntry.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ControlledRegisterEntryType.IssueToPatient,
            3m, DateTimeOffset.UtcNow, Guid.NewGuid());

        // There is no mutator to change the posted quantity: the type exposes none, which is what
        // "no silent editing" means in practice rather than as a policy statement.
        Assert.Equal(3m, original.Quantity);

        // A reversal that does not name what it reverses is a new event pretending to be a
        // correction, and is refused.
        var performer = Guid.NewGuid();
        var witness = Guid.NewGuid();
        var reason = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => ControlledDrugRegisterEntry.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ControlledRegisterEntryType.ReversalAdjustment,
            3m, DateTimeOffset.UtcNow, performer, witnessUserId: witness, reasonItemId: reason));

        var reversal = ControlledDrugRegisterEntry.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ControlledRegisterEntryType.ReversalAdjustment,
            3m, DateTimeOffset.UtcNow, performer, witnessUserId: witness, reversesEntryId: original.Id, reasonItemId: reason);

        Assert.Equal(original.Id, reversal.ReversesEntryId);
        Assert.Equal(witness, reversal.WitnessUserId);

        // And a reversal witnessed by the person making it is not witnessed at all.
        Assert.Throws<ArgumentException>(() => ControlledDrugRegisterEntry.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ControlledRegisterEntryType.ReversalAdjustment,
            3m, DateTimeOffset.UtcNow, performer, witnessUserId: performer, reversesEntryId: original.Id, reasonItemId: reason));
    }

    // ---- Enhanced audit ------------------------------------------------------------------------------

    [Fact]
    public async Task AnExportIsItselfRecorded_WithTheRangeAndHowManyRowsLeftTheBuilding()
    {
        var world = await BuildAsync();

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 2m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var exported = await new ExportControlledRegisterCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(
                new ExportControlledRegisterCommand(
                    world.LocationId, _clock.UtcNow.AddDays(-1), _clock.UtcNow.AddDays(1), Format: "CSV"),
                CancellationToken.None);

        Assert.True(exported.IsSuccess, exported.IsFailure ? exported.FirstError.Message : null);
        Assert.NotEmpty(exported.Value.Rows);

        _fixture.DbContext.ChangeTracker.Clear();
        var audit = await _fixture.DbContext.ControlledAccessRecords
            .SingleAsync(a => a.Kind == ControlledAccessKind.RegisterExport);

        Assert.Equal(_currentUser.UserId, audit.UserId);
        Assert.Equal(world.LocationId, audit.PharmacyLocationId);
        Assert.Equal(exported.Value.Rows.Count, audit.RowCount);
        Assert.Equal("CSV", audit.Format);
        Assert.NotNull(audit.FromDate);
        Assert.NotNull(audit.ToDate);
    }

    [Fact]
    public async Task ReadingAPatientsControlledHistory_IsRecordedAgainstTheReader()
    {
        var world = await BuildAsync();

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 2m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var history = await new PatientControlledHistoryQueryHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new PatientControlledHistoryQuery(world.PatientId), CancellationToken.None);

        Assert.True(history.IsSuccess, history.IsFailure ? history.FirstError.Message : null);
        Assert.NotEmpty(history.Value.Entries);

        _fixture.DbContext.ChangeTracker.Clear();
        var audit = await _fixture.DbContext.ControlledAccessRecords
            .SingleAsync(a => a.Kind == ControlledAccessKind.PatientHistoryView);

        Assert.Equal(_currentUser.UserId, audit.UserId);
        Assert.Equal(world.PatientId, audit.PatientId);
        Assert.Equal(history.Value.Entries.Count, audit.RowCount);

        // The log is readable, which is the point of keeping it.
        var log = await new ControlledAccessLogQueryHandler(_fixture.DbContext)
            .Handle(new ControlledAccessLogQuery(PatientId: world.PatientId), CancellationToken.None);

        Assert.True(log.IsSuccess);
        Assert.Single(log.Value);
    }

    private sealed record World(
        Guid OrderId,
        Guid ProductId,
        Guid LocationId,
        Guid LotId,
        Guid WitnessId,
        /// <summary>A third person, in neither half of the chain. HIS-151 made a destruction witness
        /// have to be one: before it, this suite reused <c>WitnessId</c> for the collection AND the
        /// destruction, so the test named "...AndTakesTwoDifferentWitnesses" took one.</summary>
        Guid SecondWitnessId,
        Guid PatientId,
        Guid WasteReasonId,
        Guid MethodItemId,
        Guid ScheduleItemId);

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var wasteCatalog = ClinicalCatalog.Create("reason-pharmacy-waste", "Waste Reasons", null, null, isSystem: true);
        var methodCatalog = ClinicalCatalog.Create(
            "controlled-destruction-method", "Destruction Methods", null, null, isSystem: true);
        db.ClinicalCatalogs.AddRange(wasteCatalog, methodCatalog);
        await db.SaveChangesAsync();

        var wasteReason = ClinicalCatalogItem.Create(wasteCatalog.Id, "EXPIRED", "Expired stock");
        var method = ClinicalCatalogItem.Create(methodCatalog.Id, "DENATURING-KIT", "Denaturing kit");
        db.ClinicalCatalogItems.AddRange(wasteReason, method);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wit", "Ness"), ContactInfo.Create("witness@example.test"));
        var secondWitness = AppUser.Create(
            "witness-2", "hash", PersonName.Create("Seco", "Ndwitness"), ContactInfo.Create("witness2@example.test"));
        db.AppUsers.AddRange(pharmacist, witness, secondWitness);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-CD", "Controlled Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "CD", "Controlled Cupboard", PharmacyServiceType.Inpatient, warehouse.Id, allowsControlledDrugs: true);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "MORPH-A", "Morphine sulfate", item.Id, 10m);
        db.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-CD", new DateOnly(2027, 6, 30));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Morphine", "10 mg", MedicationRoute.IV, "PRN",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Morphine 10 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        order.AssignToLocation(location.Id);
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
        db.PharmacyOrders.Add(order);

        db.PharmacyVerifications.Add(PharmacyVerification.Create(
            order.Id, 1, pharmacist.Id, VerificationOutcome.Verified, _clock.UtcNow));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            order.Id, product.Id, location.Id, lot.Id, witness.Id, secondWitness.Id, patient.Id,
            wasteReason.Id, method.Id, catalogs.ControlledCategoryId);
    }

    public void Dispose() => _fixture.Dispose();
}
