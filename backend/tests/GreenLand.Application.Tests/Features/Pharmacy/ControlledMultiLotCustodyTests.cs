using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// A controlled drug dispensed from N lots has N custody entries (HIS-144).
///
/// <para>
/// <b>The defect.</b> The register read <see cref="DispenseLine.StockLotId"/>, which HIS-106
/// deliberately keeps populated with the <b>primary</b> lot so that readers written before
/// allocations existed still see a real lot. For a single-lot line that is exactly right. For a
/// multi-lot line it recorded one lot and omitted the rest -- and a controlled-drug custody chain
/// that omits a lot is the one record in this module whose whole purpose is to be complete.
/// </para>
///
/// <para>
/// <b>The quantity is apportioned, not copied from the allocation.</b> An allocation's quantity is in
/// <b>stock</b> units -- "20 tablets of a 10-tablet box is 2" -- while the register records the
/// line's <b>dispensing</b> quantity and carries no unit of its own. Posting allocation quantities
/// would have quietly turned every controlled entry from tablets into boxes, which is worse than the
/// bug being fixed. These tests pin both halves: the entries name the right lots, and they still sum
/// to the line in the line's own unit.
/// </para>
/// </summary>
public class ControlledMultiLotCustodyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 9, 23, 9, 0, 0, TimeSpan.Zero));

    private ControlledDrugRegistrar Registrar() => new(_fixture.DbContext);

    [Fact]
    public async Task ASingleLotLine_ProducesExactlyWhatItAlwaysDid()
    {
        var world = await BuildAsync();
        var line = await LineAsync(world, quantity: 20m, shares: [(world.LotA, 2m, 1)]);

        var posted = await Registrar().RecordDispenseAsync(
            world.LocationId, world.PatientId, world.OrderId, [line], world.PharmacistId, world.WitnessId,
            _clock.UtcNow, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();

        Assert.Equal(1, posted.Value);

        var entry = Assert.Single(await _fixture.DbContext.ControlledDrugRegisterEntries.ToListAsync());

        // Byte for byte what it was: one entry, the line's own quantity in the line's own unit --
        // 20 tablets, NOT the 2 boxes the allocation counts -- the primary lot, and both signatures.
        Assert.Equal(20m, entry.Quantity);
        Assert.Equal(world.LotA, entry.StockLotId);
        Assert.Equal(ControlledRegisterEntryType.IssueToPatient, entry.EntryType);
        Assert.Equal(world.PharmacistId, entry.PerformedByUserId);
        Assert.Equal(world.WitnessId, entry.WitnessUserId);
        Assert.Equal(world.PatientId, entry.PatientId);
        Assert.Equal(world.OrderId, entry.PharmacyOrderId);
        Assert.Equal(line.Id, entry.DispenseLineId);
    }

    [Fact]
    public async Task ALineWithNoAllocationsAtAll_IsAlsoUnchanged()
    {
        // Every line written before HIS-106, and every item that is not lot-tracked.
        var world = await BuildAsync();
        var line = await LineAsync(world, quantity: 7m, shares: [], stockLotId: null);

        await Registrar().RecordDispenseAsync(
            world.LocationId, world.PatientId, world.OrderId, [line], world.PharmacistId, null,
            _clock.UtcNow, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();

        var entry = Assert.Single(await _fixture.DbContext.ControlledDrugRegisterEntries.ToListAsync());
        Assert.Equal(7m, entry.Quantity);
        Assert.Null(entry.StockLotId);
    }

    [Fact]
    public async Task AMultiLotLine_GetsOneEntryPerLot_WithThatLotsShare()
    {
        var world = await BuildAsync();

        // 30 tablets: 2 boxes from lot A, 1 from lot B. The register must say 20 and 10, not 2 and 1.
        var line = await LineAsync(world, quantity: 30m, shares: [(world.LotA, 2m, 1), (world.LotB, 1m, 2)]);

        var posted = await Registrar().RecordDispenseAsync(
            world.LocationId, world.PatientId, world.OrderId, [line], world.PharmacistId, world.WitnessId,
            _clock.UtcNow, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();

        Assert.Equal(2, posted.Value);

        var entries = await _fixture.DbContext.ControlledDrugRegisterEntries.ToListAsync();

        Assert.Equal(2, entries.Count);
        Assert.Equal([world.LotA, world.LotB], entries.OrderBy(e => e.Quantity == 20m ? 0 : 1).Select(e => e.StockLotId));
        Assert.Equal(20m, entries.Single(e => e.StockLotId == world.LotA).Quantity);
        Assert.Equal(10m, entries.Single(e => e.StockLotId == world.LotB).Quantity);

        // The custody chain still adds up to what left the shelf, in the unit it left it in.
        Assert.Equal(30m, entries.Sum(e => e.Quantity));

        // Signatures are the line's, unchanged and on every entry -- HIS-090's attestation shape is
        // not re-invented per lot.
        Assert.All(entries, e =>
        {
            Assert.Equal(world.PharmacistId, e.PerformedByUserId);
            Assert.Equal(world.WitnessId, e.WitnessUserId);
            Assert.Equal(ControlledRegisterEntryType.IssueToPatient, e.EntryType);
        });
    }

    [Fact]
    public async Task AnApportionmentThatDoesNotDivideEvenly_StillSumsToTheLine()
    {
        var world = await BuildAsync();

        // 10 tablets across a 1/2 split: 3.3333 and the remainder. The last lot takes what is left so
        // the register cannot lose or invent a dose to rounding.
        var line = await LineAsync(world, quantity: 10m, shares: [(world.LotA, 1m, 1), (world.LotB, 2m, 2)]);

        await Registrar().RecordDispenseAsync(
            world.LocationId, world.PatientId, world.OrderId, [line], world.PharmacistId, world.WitnessId,
            _clock.UtcNow, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();

        var entries = await _fixture.DbContext.ControlledDrugRegisterEntries.ToListAsync();

        Assert.Equal(2, entries.Count);
        Assert.Equal(10m, entries.Sum(e => e.Quantity));
        Assert.All(entries, e => Assert.True(e.Quantity > 0m, "a custody entry for nothing is not a custody entry"));
    }

    // ---- The guard -------------------------------------------------------------------------------

    [Fact]
    public async Task ALineThatNamesALotWithNoAllocation_IsRefusedAtTheSaveBoundary()
    {
        var world = await BuildAsync();

        var line = DispenseLine.Create(
            world.DispenseId, world.ConceptId, world.ProductId, world.ItemId, 5m, world.LotA);

        _fixture.DbContext.DispenseLines.Add(line);

        // This is the "third path" HIS-106 warned about: a line that claims a lot without saying
        // which lots it drew on. It vanishes from the exposure reports and gives a controlled drug a
        // custody chain against a lot it never proved it took anything from.
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _fixture.DbContext.SaveChangesAsync());

        Assert.Contains("LotAllocation", refused.Message, StringComparison.Ordinal);
        Assert.Contains(line.Id.ToString(), refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALineWithNoLotAtAll_IsNotRefused()
    {
        // An item that is not lot-tracked has neither a lot nor allocations, and that is legitimate:
        // DispenseFeature allocates only when the policy actually chose a lot. A guard that refused
        // this would break the path it is meant to protect.
        var world = await BuildAsync();

        var line = DispenseLine.Create(
            world.DispenseId, world.ConceptId, world.ProductId, world.ItemId, 5m, stockLotId: null);

        _fixture.DbContext.DispenseLines.Add(line);

        await _fixture.DbContext.SaveChangesAsync();

        Assert.NotEmpty(await _fixture.DbContext.DispenseLines.ToListAsync());
    }

    [Fact]
    public async Task ALineWithItsAllocations_SavesNormally()
    {
        var world = await BuildAsync();
        var line = await LineAsync(world, quantity: 30m, shares: [(world.LotA, 2m, 1), (world.LotB, 1m, 2)]);

        Assert.Equal(2, line.Allocations.Count);
        Assert.NotNull(await _fixture.DbContext.DispenseLines.FirstOrDefaultAsync(l => l.Id == line.Id));
    }

    // ---- The world -------------------------------------------------------------------------------

    private sealed record World(
        Guid LocationId, Guid PatientId, Guid OrderId, Guid DispenseId, Guid ConceptId, Guid ProductId,
        Guid ItemId, Guid LotA, Guid LotB, Guid PharmacistId, Guid WitnessId);

    private async Task<DispenseLine> LineAsync(
        World world, decimal quantity, (Guid Lot, decimal Quantity, int Rank)[] shares, Guid? stockLotId = null)
    {
        var line = DispenseLine.Create(
            world.DispenseId, world.ConceptId, world.ProductId, world.ItemId, quantity,
            shares.Length > 0 ? shares[0].Lot : stockLotId);

        if (shares.Length > 0)
        {
            line.AllocateLots(shares.Select(s => new LotShare(s.Lot, s.Quantity, s.Rank, null, null)));
        }

        _fixture.DbContext.DispenseLines.Add(line);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.DispenseLines
            .Include(l => l.Allocations)
            .FirstAsync(l => l.Id == line.Id);
    }

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharm", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("p@example.test"));
        var witness = AppUser.Create("witness", "hash", PersonName.Create("Wil", "Ness"), ContactInfo.Create("w@example.test"));
        db.AppUsers.AddRange(pharmacist, witness);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("WH-CD", "Controlled Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "MAIN-CD", "Main", PharmacyServiceType.Inpatient, warehouse.Id, allowsControlledDrugs: true);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var concept = MedicationConcept.Create(
            "MORPH-10", "Morphine", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-CD");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "MORPH-P", "Morphine", item.Id, 1m);
        db.MedicationProducts.Add(product);

        var lotA = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 1));
        var lotB = StockLot.Create(item.Id, "LOT-B", new DateOnly(2027, 6, 1));
        db.StockLots.AddRange(lotA, lotB);
        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Morphine", "10 mg", MedicationRoute.IV, "PRN",
            new DateOnly(2026, 9, 20), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Morphine", MedicationRoute.IV,
            new DateOnly(2026, 9, 20), _clock.UtcNow, concept.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        var dispense = Dispense.Create("DISP-CD-1", order.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id);
        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            location.Id, patient.Id, order.Id, dispense.Id, concept.Id, product.Id, item.Id,
            lotA.Id, lotB.Id, pharmacist.Id, witness.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
