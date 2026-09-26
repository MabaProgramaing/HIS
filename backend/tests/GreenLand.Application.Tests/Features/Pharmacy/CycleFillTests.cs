using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Unit-dose cycle fill (spec §25, §12; HIS-054): the doses a ward needs in the window from the eMAR
/// schedule, less what it holds, filled as one batch of partial fills under one manifest.
/// </summary>
public class CycleFillTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler Finalize() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private MarkDispenseDeliveredCommandHandler Deliver() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private GetCycleFillProposalQueryHandler Proposal() => new(_fixture.DbContext, Gateway(), _clock);

    private ExecuteCycleFillCommandHandler Execute() => new(_fixture.DbContext, Finalize(), Deliver(), _currentUser, _clock);

    [Fact]
    public void ThePlanner_SubtractsWhatTheWardHolds_AndNamesTheManifestByWardAndWindow()
    {
        // Six delivered, two given, one returned: three on the ward. Four due: one to send.
        Assert.Equal(3m, CycleFillPlanner.OnWard(6m, 2, 1m));
        Assert.Equal(1m, CycleFillPlanner.Proposed(4, 3m));
        Assert.Equal(0m, CycleFillPlanner.Proposed(2, 5m));

        var ward = Guid.Parse("0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0");
        var key = CycleFillPlanner.ManifestKey(ward, new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
        Assert.Equal("CF-0F1E2D3C-202606010800", key);
        Assert.Equal(key, CycleFillPlanner.ManifestKey(ward, new DateTimeOffset(2026, 6, 1, 8, 0, 30, TimeSpan.Zero).AddSeconds(-30)));
    }

    [Fact]
    public async Task TheProposal_ListsDosesDueInTheWindow_LessWhatWasAlreadyDelivered()
    {
        var world = await BuildWorldAsync();

        // Three doses in the next 24 h, one the day after. One unit already on the ward, not given.
        await ScheduleAsync(world.Amox, [4, 12, 20, 30]);
        await DeliverUnitsAsync(world, world.Amox, 1m);

        var result = await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var proposal = result.Value;

        Assert.Equal("Ward A", proposal.WardName);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero), proposal.WindowStart);
        Assert.Equal(new DateTimeOffset(2026, 6, 2, 8, 0, 0, TimeSpan.Zero), proposal.WindowEnd);

        var amox = Assert.Single(proposal.Lines, l => l.PharmacyOrderId == world.Amox.OrderId);
        Assert.Equal(3, amox.DosesDue);
        Assert.Equal(1m, amox.OnWard);
        Assert.Equal(2m, amox.ProposedQuantity);
        Assert.Equal("B-01", amox.BedCode);
        Assert.Equal(world.Amox.ProductId, amox.MedicationProductId);
        Assert.Equal(world.Amox.LotId, amox.StockLotId);
        Assert.False(amox.IsExcluded);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero), amox.FirstDueAt);

        // Nothing due for the other order in the window: not listed.
        Assert.DoesNotContain(proposal.Lines, l => l.PharmacyOrderId == world.Morphine.OrderId);
    }

    [Fact]
    public async Task TheProposal_ExcludesControlledMedication_WithTheReason()
    {
        var world = await BuildWorldAsync();
        await ScheduleAsync(world.Amox, [4]);
        await ScheduleAsync(world.Morphine, [6]);

        var proposal = (await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None)).Value;

        var morphine = Assert.Single(proposal.Lines, l => l.PharmacyOrderId == world.Morphine.OrderId);
        Assert.True(morphine.IsExcluded);
        Assert.Contains("double-check", morphine.ExclusionReason);
        Assert.Equal(0m, morphine.ProposedQuantity);
        // Excluded lines sort last.
        Assert.Equal(world.Morphine.OrderId, proposal.Lines[^1].PharmacyOrderId);
    }

    [Fact]
    public async Task TheProposal_SkipsAHeldOrDiscontinuedPharmacyOrder()
    {
        // Spec §15/§12 (HIS-082): a prescriber's hold pauses the ward's fill, and a stopped order is
        // not filled at all. Both fall out because the cycle fill only reads dispensable statuses --
        // this is the test that says so, so a later widening of that set cannot pass unnoticed.
        var world = await BuildWorldAsync();
        await ScheduleAsync(world.Amox, [4, 12]);
        await ScheduleAsync(world.Para, [4, 12]);

        var amox = await _fixture.DbContext.PharmacyOrders.FirstAsync(o => o.Id == world.Amox.OrderId);
        amox.HoldForPrescriber(_clock.UtcNow);
        var para = await _fixture.DbContext.PharmacyOrders.FirstAsync(o => o.Id == world.Para.OrderId);
        para.Discontinue(_clock.UtcNow, "Course finished");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var proposal = (await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None)).Value;

        Assert.DoesNotContain(proposal.Lines, l => l.PharmacyOrderId == world.Amox.OrderId);
        Assert.DoesNotContain(proposal.Lines, l => l.PharmacyOrderId == world.Para.OrderId);
    }

    [Fact]
    public async Task Execution_CreatesOneFillPerLine_UnderOneManifest_AndDeliversTheBatch()
    {
        var world = await BuildWorldAsync();
        await ScheduleAsync(world.Amox, [4, 12]);
        await ScheduleAsync(world.Para, [4, 12, 20]);

        var proposal = (await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None)).Value;
        var lines = proposal.Lines.Where(l => !l.IsExcluded)
            .Select(l => new CycleFillLineInput(l.PharmacyOrderId, l.MedicationProductId!.Value, l.ProposedQuantity, l.StockLotId))
            .ToList();
        Assert.Equal(2, lines.Count);

        var result = await Execute().Handle(
            new ExecuteCycleFillCommand(world.WardId, world.LocationId, proposal.WindowStart, 24, lines, ReceivedByUserId: world.NurseId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var manifest = result.Value;

        Assert.Equal(proposal.ManifestKey, manifest.ManifestKey);
        Assert.False(manifest.Replayed);
        Assert.True(manifest.Delivered);
        Assert.Equal(2, manifest.Lines.Count);
        Assert.Equal(["Amoxicillin 500 mg", "Paracetamol 500 mg"], manifest.Lines.Select(l => l.MedicationDisplay).Order());
        Assert.Equal(5m, manifest.Lines.Sum(l => l.Quantity));

        _fixture.DbContext.ChangeTracker.Clear();

        var dispenses = await _fixture.DbContext.Dispenses.Where(d => d.Notes == CycleFillPlanner.ManifestNote(manifest.ManifestKey)).ToListAsync();
        Assert.Equal(2, dispenses.Count);
        Assert.All(dispenses, d => Assert.NotNull(d.DeliveredAt));
        Assert.All(dispenses, d => Assert.Equal(world.NurseId, d.ReceivedByUserId));

        // Stock left the pharmacy: 50 - 2 amoxicillin, 50 - 3 paracetamol.
        Assert.Equal(48m, await Gateway().GetAvailableQuantityAsync(world.Amox.ItemId, world.WarehouseId, null, CancellationToken.None));
        Assert.Equal(47m, await Gateway().GetAvailableQuantityAsync(world.Para.ItemId, world.WarehouseId, null, CancellationToken.None));

        // The next proposal for the same window sees the ward supplied.
        var after = (await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None)).Value;
        Assert.All(after.Lines.Where(l => !l.IsExcluded), l => Assert.Equal(0m, l.ProposedQuantity));
    }

    [Fact]
    public async Task ExecutingTheSameProposalAgain_ReturnsTheExistingFills_AndIssuesNothingMore()
    {
        var world = await BuildWorldAsync();
        await ScheduleAsync(world.Amox, [4, 12]);

        var proposal = (await Proposal().Handle(new GetCycleFillProposalQuery(world.WardId, world.LocationId, 24), CancellationToken.None)).Value;
        var line = proposal.Lines.Single(l => l.PharmacyOrderId == world.Amox.OrderId);
        var command = new ExecuteCycleFillCommand(
            world.WardId, world.LocationId, proposal.WindowStart, 24,
            [new CycleFillLineInput(line.PharmacyOrderId, line.MedicationProductId!.Value, line.ProposedQuantity, line.StockLotId)]);

        var first = await Execute().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Execute().Handle(command, CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Equal(first.Value.Lines.Select(l => l.DispenseId), second.Value.Lines.Select(l => l.DispenseId));
        Assert.Equal(1, await _fixture.DbContext.Dispenses.CountAsync());
        Assert.Equal(48m, await Gateway().GetAvailableQuantityAsync(world.Amox.ItemId, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task Execution_RefusesAControlledLine_BeforeAnyFillIsMade()
    {
        var world = await BuildWorldAsync();
        await ScheduleAsync(world.Amox, [4]);
        await ScheduleAsync(world.Morphine, [4]);

        var windowStart = new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
        var result = await Execute().Handle(
            new ExecuteCycleFillCommand(world.WardId, world.LocationId, windowStart, 24,
            [
                new CycleFillLineInput(world.Amox.OrderId, world.Amox.ProductId, 1m, world.Amox.LotId),
                new CycleFillLineInput(world.Morphine.OrderId, world.Morphine.ProductId, 1m, world.Morphine.LotId),
            ]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleFill.DoubleCheckRequired", result.FirstError.Code);
        Assert.Equal(0, await _fixture.DbContext.Dispenses.CountAsync());
    }

    // ---- Fixture ---------------------------------------------------------------------------------

    private sealed record Med(Guid OrderId, Guid MedicationOrderId, Guid ProductId, Guid ItemId, Guid LotId);

    private sealed record World(Guid WardId, Guid LocationId, Guid WarehouseId, Guid PatientId, Guid NurseId, Med Amox, Med Para, Med Morphine);

    private async Task ScheduleAsync(Med med, int[] hoursFromNow)
    {
        var patientId = await _fixture.DbContext.PharmacyOrders.Where(o => o.Id == med.OrderId).Select(o => o.PatientId).SingleAsync();

        foreach (var hours in hoursFromNow)
        {
            _fixture.DbContext.MedicationAdministrations.Add(
                MedicationAdministration.Create(patientId, med.MedicationOrderId, "dose", _clock.UtcNow.AddHours(hours), "1"));
        }

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>A partial fill already delivered to the ward, outside any cycle.</summary>
    private async Task DeliverUnitsAsync(World world, Med med, decimal quantity)
    {
        var fill = await Finalize().Handle(
            new FinalizeDispenseCommand(med.OrderId, world.LocationId, [new DispenseLineInput(med.ProductId, quantity, med.LotId)]),
            CancellationToken.None);
        Assert.True(fill.IsSuccess, fill.IsFailure ? fill.FirstError.Message : null);

        var delivered = await Deliver().Handle(new MarkDispenseDeliveredCommand(fill.Value, world.NurseId), CancellationToken.None);
        Assert.True(delivered.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<World> BuildWorldAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var nurse = AppUser.Create("nurse", "hash", PersonName.Create("Nia", "Nurse"), ContactInfo.Create("nurse@example.test"));
        db.AppUsers.AddRange(pharmacist, nurse);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var ward = Ward.Create("WA", "Ward A");
        db.Wards.Add(ward);
        var room = Room.Create(ward.Id, "R1");
        db.Rooms.Add(room);
        var bed = Bed.Create(room.Id, "B-01");
        db.Beds.Add(bed);
        await db.SaveChangesAsync();

        db.Admissions.Add(Admission.Create(
            patient.Id, AdmissionType.Elective, AdmissionSource.OutpatientClinic, pharmacist.Id, ward.Id, room.Id, bed.Id, _clock.UtcNow.AddDays(-1), encounter.Id));

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);
        await db.SaveChangesAsync();

        var amox = await MedicationAsync(db, catalogs, patient.Id, encounter.Id, pharmacist.Id, location.Id, warehouse.Id,
            "AMOX-500", "Amoxicillin 500 mg", "DRUG-1", "Amoxil", "LOT-A", controlled: false);
        var para = await MedicationAsync(db, catalogs, patient.Id, encounter.Id, pharmacist.Id, location.Id, warehouse.Id,
            "PARA-500", "Paracetamol 500 mg", "DRUG-2", "Panadol", "LOT-P", controlled: false);
        var morphine = await MedicationAsync(db, catalogs, patient.Id, encounter.Id, pharmacist.Id, location.Id, warehouse.Id,
            "MORPH-10", "Morphine 10 mg", "DRUG-3", "Morphine", "LOT-M", controlled: true);

        db.ChangeTracker.Clear();

        return new World(ward.Id, location.Id, warehouse.Id, patient.Id, nurse.Id, amox, para, morphine);
    }

    private async Task<Med> MedicationAsync(
        GreenLand.Persistence.ApplicationDbContext db, PharmacyTestData.Catalogs catalogs, Guid patientId, Guid encounterId, Guid prescriberId,
        Guid locationId, Guid warehouseId, string code, string display, string itemCode, string brand, string lotNumber, bool controlled)
    {
        var concept = MedicationConcept.Create(code, display, catalogs.DoseFormId, catalogs.RouteId,
            isControlled: controlled, controlledCategoryItemId: controlled ? catalogs.ControlledCategoryId : null);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, itemCode);
        var product = MedicationProduct.Create(concept.Id, code + "-P", brand, item.Id, 1m);
        db.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, lotNumber, new DateOnly(2027, 1, 31));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(item.Id, warehouseId, null, lot.Id, StockStatus.Available, 50m));

        var medicationOrder = MedicationOrder.Create(
            patientId, encounterId, display, "1 unit", MedicationRoute.Oral, "QDS", new DateOnly(2026, 6, 1), prescriberId, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patientId, encounterId, display, MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        order.AssignToLocation(locationId);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        // Verified, so it may be dispensed against.
        var verify = await new VerifyPharmacyOrderCommandHandler(_fixture.UnitOfWork, db, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture))
            .Handle(new VerifyPharmacyOrderCommand(order.Id, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);
        Assert.True(verify.IsSuccess, verify.IsFailure ? verify.FirstError.Message : null);

        return new Med(order.Id, medicationOrder.Id, product.Id, item.Id, lot.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
