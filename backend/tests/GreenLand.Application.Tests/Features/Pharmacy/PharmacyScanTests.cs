using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The handheld scan (HIS-067): one endpoint reads a manifest key back to its fills and their
/// delivery state, a register location code back to the controlled products held there with the
/// balance the register expects, and anything else as a dispense label -- routed by the code's
/// shape, each behind its own query.
/// </summary>
public class PharmacyScanTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ManifestKey_ReadsBackTheFills_WithWhichHaveReachedTheWard()
    {
        var world = await SeedAsync();
        var key = CycleFillPlanner.ManifestKey(world.WardId, new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

        var result = await Router().Handle(new ResolvePharmacyScanQuery(key.ToLowerInvariant()), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        Assert.Equal(PharmacyScanKinds.Manifest, result.Value.Kind);
        var manifest = result.Value.Manifest!;
        Assert.Equal(key, manifest.ManifestKey);
        Assert.Equal(world.WardId, manifest.WardId);
        Assert.Equal("Ward 3", manifest.WardName);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero), manifest.WindowStart);
        Assert.Equal(2, manifest.Lines.Count);
        Assert.Equal(1, manifest.DeliveredCount);
        Assert.Equal(["DISP-2026-000001", "DISP-2026-000002"], manifest.Lines.Select(l => l.DispenseNumber).ToArray());
        Assert.True(manifest.Lines[0].Delivered);
        Assert.False(manifest.Lines[1].Delivered);
        Assert.Equal("Morphine sulfate", manifest.Lines[0].ProductName);
        Assert.Equal(2m, manifest.Lines[0].Quantity);

        var unknown = await Router().Handle(new ResolvePharmacyScanQuery("CF-DEADBEEF-202606010800"), CancellationToken.None);
        Assert.Equal("Manifest.NotFound", unknown.FirstError.Code);
    }

    [Fact]
    public async Task RegisterLocationCode_ReadsBackTheControlledProducts_WithTheBalanceTheRegisterExpects()
    {
        var world = await SeedAsync();

        var result = await Router().Handle(new ResolvePharmacyScanQuery(" cd "), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        Assert.Equal(PharmacyScanKinds.RegisterLocation, result.Value.Kind);
        var location = result.Value.RegisterLocation!;
        Assert.Equal(world.LocationId, location.PharmacyLocationId);
        Assert.Equal("CD", location.Code);
        Assert.True(location.AllowsControlledDrugs);
        var product = Assert.Single(location.Products);
        Assert.Equal(world.ProductId, product.MedicationProductId);
        Assert.Equal(world.LotId, product.StockLotId);
        Assert.Equal("LOT-CD", product.LotNumber);
        Assert.Equal(88m, product.ExpectedBalance); // 100 opening - 10 issued - 2 transferred out
        Assert.Null(product.LastCountedAt);
    }

    [Fact]
    public async Task AnythingElse_IsReadAsADispenseLabel_AndNothingIsRefused()
    {
        await SeedAsync();

        var line = await Router().Handle(new ResolvePharmacyScanQuery("DISP-2026-000001/01"), CancellationToken.None);
        Assert.True(line.IsSuccess, line.FirstError.Message);
        Assert.Equal(PharmacyScanKinds.DispenseLine, line.Value.Kind);
        Assert.Equal("DISP-2026-000001", line.Value.DispenseLine!.DispenseNumber);
        Assert.Equal(1, line.Value.DispenseLine.LineOrdinal);

        var carton = await Router().Handle(new ResolvePharmacyScanQuery("0104006381333931" + "10LOT-CD"), CancellationToken.None);
        Assert.Equal("DispenseScan.NotADispenseLabel", carton.FirstError.Code);

        var empty = await Router().Handle(new ResolvePharmacyScanQuery("  "), CancellationToken.None);
        Assert.Equal("PharmacyScan.Empty", empty.FirstError.Code);
    }

    private ResolvePharmacyScanQueryHandler Router() => new(new ScanSender(_fixture, _clock), _fixture.DbContext);

    /// <summary>Routes the three resolutions to their handlers, the way the pipeline does in the app.</summary>
    private sealed class ScanSender(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) => request switch
        {
            ResolveManifestScanQuery q => (TResponse)(object)await new ResolveManifestScanQueryHandler(fixture.DbContext).Handle(q, cancellationToken),
            ResolveRegisterLocationScanQuery q => (TResponse)(object)await new ResolveRegisterLocationScanQueryHandler(fixture.DbContext).Handle(q, cancellationToken),
            ResolveDispenseScanQuery q => (TResponse)(object)await new ResolveDispenseScanQueryHandler(fixture.DbContext, clock).Handle(q, cancellationToken),
            _ => throw new NotSupportedException(request.GetType().Name),
        };

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed record World(Guid WardId, Guid LocationId, Guid ProductId, Guid LotId);

    private async Task<World> SeedAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var nurse = AppUser.Create("nurse", "hash", PersonName.Create("Nur", "Se"), ContactInfo.Create("nurse@example.test"));
        db.AppUsers.AddRange(pharmacist, nurse);

        var ward = Ward.Create("W3", "Ward 3");
        db.Wards.Add(ward);

        var warehouse = Warehouse.Create("PH-CD", "Controlled Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("CD", "Controlled Cupboard", PharmacyServiceType.Inpatient, warehouse.Id, allowsControlledDrugs: true);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId, isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);
        db.MedicationConcepts.Add(concept);
        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "MORPH-A", "Morphine sulfate", item.Id, 10m);
        db.MedicationProducts.Add(product);
        var lot = StockLot.Create(item.Id, "LOT-CD", new DateOnly(2027, 6, 30));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        var at = new DateTimeOffset(2026, 5, 31, 23, 0, 0, TimeSpan.Zero);
        db.ControlledDrugRegisterEntries.AddRange(
            ControlledDrugRegisterEntry.Create(location.Id, concept.Id, product.Id, ControlledRegisterEntryType.OpeningBalance, 100m, at, pharmacist.Id, lot.Id),
            ControlledDrugRegisterEntry.Create(location.Id, concept.Id, product.Id, ControlledRegisterEntryType.IssueToPatient, 10m, at.AddHours(1), pharmacist.Id, lot.Id),
            ControlledDrugRegisterEntry.Create(location.Id, concept.Id, product.Id, ControlledRegisterEntryType.TransferOut, 2m, at.AddHours(2), pharmacist.Id, lot.Id, witnessUserId: nurse.Id));

        var windowStart = new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
        var note = CycleFillPlanner.ManifestNote(CycleFillPlanner.ManifestKey(ward.Id, windowStart));

        for (var i = 1; i <= 2; i++)
        {
            var patient = Patient.Create(PersonName.Create($"Pat{i}", "Ient"), new DateOnly(1990, 1, i), BiologicalSex.Male);
            db.Patients.Add(patient);
            await db.SaveChangesAsync();
            var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
            db.Encounters.Add(encounter);
            var medicationOrder = MedicationOrder.Create(patient.Id, encounter.Id, "Morphine", "10 mg", MedicationRoute.IV, "PRN", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
            db.MedicationOrders.Add(medicationOrder);
            await db.SaveChangesAsync();
            var order = PharmacyOrder.Create(medicationOrder.Id, patient.Id, encounter.Id, "Morphine 10 mg", MedicationRoute.IV, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
            order.AssignToLocation(location.Id);
            db.PharmacyOrders.Add(order);
            await db.SaveChangesAsync();

            var dispense = Dispense.Create($"DISP-2026-00000{i}", order.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id, notes: note);
            db.Dispenses.Add(dispense);
            // A line that names a lot has to say which lots it drew on (HIS-144). A single lot is
            // one share; without it the guard refuses the save, which is the point of the guard.
            var scannedLine = DispenseLine.Create(
                dispense.Id, concept.Id, product.Id, item.Id, 2m, lot.Id, "LOT-CD", new DateOnly(2027, 6, 30));
            scannedLine.AllocateLots([new LotShare(lot.Id, 2m, 1, "LOT-CD", new DateOnly(2027, 6, 30))]);
            db.DispenseLines.Add(scannedLine);
            dispense.BeginStockCommit();
            dispense.CompleteStockCommit(_clock.UtcNow, true);
            if (i == 1)
                dispense.MarkDelivered(nurse.Id, _clock.UtcNow);
            await db.SaveChangesAsync();
        }

        db.ChangeTracker.Clear();
        return new World(ward.Id, location.Id, product.Id, lot.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
