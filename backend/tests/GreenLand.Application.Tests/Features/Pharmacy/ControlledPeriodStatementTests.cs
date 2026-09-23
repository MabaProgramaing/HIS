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
/// The controlled-drug period statement and its export (spec §22; HIS-116).
///
/// <para>
/// Two things this file is really about: the arithmetic has to close, and a disagreement with
/// Inventory is <b>listed, never netted</b> — silently correcting the register to match the shelf is
/// how a diversion becomes a rounding difference.
/// </para>
/// </summary>
public class ControlledPeriodStatementTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));

    private ControlledPeriodStatementQueryHandler Statement() => new(_fixture.DbContext, _clock);

    private ExportControlledPeriodStatementCommandHandler Export() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private static readonly DateTimeOffset PeriodStart = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset PeriodEnd = new(2026, 3, 31, 23, 59, 59, TimeSpan.Zero);

    // ---- The arithmetic --------------------------------------------------------------------------

    /// <summary>
    /// Opening plus inbound minus outbound equals closing, and the columns are kept apart: a line
    /// with 40 received and 40 wasted is not the same fact as a line with nothing moving.
    /// </summary>
    [Fact]
    public async Task TheStatement_TiesOpeningMovementsAndClosing()
    {
        var world = await BuildWorldAsync();

        // Before the window: 100 in, 30 out. The opening balance is derived, never stored.
        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(-10));
        await AddEntryAsync(world, ControlledRegisterEntryType.IssueToPatient, 30m, PeriodStart.AddDays(-5));

        // Inside it.
        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 40m, PeriodStart.AddDays(2));
        await AddEntryAsync(world, ControlledRegisterEntryType.IssueToPatient, 25m, PeriodStart.AddDays(5));
        await AddEntryAsync(world, ControlledRegisterEntryType.Waste, 5m, PeriodStart.AddDays(6));
        await AddEntryAsync(world, ControlledRegisterEntryType.ReturnReceived, 10m, PeriodStart.AddDays(9));

        // After it: must not touch the closing.
        await AddEntryAsync(world, ControlledRegisterEntryType.IssueToPatient, 50m, PeriodEnd.AddDays(3));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var line = Assert.Single(result.Value.Lines);

        Assert.Equal(70m, line.OpeningBalance);
        Assert.Equal(40m, line.Received);
        Assert.Equal(10m, line.ReturnedIn);
        Assert.Equal(25m, line.IssuedToPatients);
        Assert.Equal(5m, line.Wasted);
        Assert.Equal(50m, line.TotalInbound);
        Assert.Equal(30m, line.TotalOutbound);
        Assert.Equal(90m, line.ClosingBalance);
        Assert.Equal(4, line.EntryCount);

        // The statement's own claim, restated as the regulator would check it.
        Assert.Equal(line.ClosingBalance, line.OpeningBalance + line.TotalInbound - line.TotalOutbound + line.Adjustments);
    }

    /// <summary>
    /// A reversal and a count adjustment can go either way, so they are summed signed. A statement
    /// that reported their absolute value would not close.
    /// </summary>
    [Fact]
    public async Task Adjustments_AreSignedSoTheStatementStillCloses()
    {
        var world = await BuildWorldAsync();

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));
        await AddEntryAsync(world, ControlledRegisterEntryType.CountAdjustment, 6m, PeriodStart.AddDays(2));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);

        // CountAdjustment is outbound, so it reduces the holding and the signed figure is negative.
        Assert.Equal(-6m, line.Adjustments);
        Assert.Equal(94m, line.ClosingBalance);
        Assert.Equal(line.ClosingBalance, line.OpeningBalance + line.TotalInbound - line.TotalOutbound + line.Adjustments);
    }

    [Fact]
    public async Task APeriodWithNoMovement_StillCarriesTheOpeningThrough()
    {
        var world = await BuildWorldAsync();

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 80m, PeriodStart.AddDays(-20));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);

        Assert.Equal(80m, line.OpeningBalance);
        Assert.Equal(80m, line.ClosingBalance);
        Assert.Equal(0, line.EntryCount);
    }

    // ---- Per schedule ----------------------------------------------------------------------------

    /// <summary>A regulator asks for Schedule II, not for "everything at this location".</summary>
    [Fact]
    public async Task NarrowingToASchedule_LeavesOutEveryOtherSchedule()
    {
        var world = await BuildWorldAsync();

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));
        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 60m, PeriodStart.AddDays(1), second: true);

        var all = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.Equal(2, all.Value.Lines.Count);

        var scheduleTwo = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd, world.ScheduleTwoId),
            CancellationToken.None);

        var line = Assert.Single(scheduleTwo.Value.Lines);
        Assert.Equal(world.ConceptId, line.MedicationConceptId);
        Assert.Equal("Schedule II", line.ControlledCategoryName);
    }

    // ---- The mismatch ----------------------------------------------------------------------------

    /// <summary>
    /// The register holding more than the shelf is the shape a diversion takes. It is listed with
    /// both numbers, and the statement reports itself as not reconciled.
    /// </summary>
    [Fact]
    public async Task ARegisterThatDisagreesWithTheShelf_IsListedRatherThanNetted()
    {
        var world = await BuildWorldAsync(onHandQuantity: 70m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        // The line still reports what the register says. It is not adjusted to match the shelf.
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(100m, line.ClosingBalance);

        var mismatch = Assert.Single(result.Value.Mismatches);
        Assert.Equal(100m, mismatch.RegisterClosingBalance);
        Assert.Equal(70m, mismatch.InventoryOnHand);
        Assert.Equal(30m, mismatch.Difference);
        Assert.Contains("investigation", mismatch.Explanation);

        Assert.False(result.Value.IsReconciled);
    }

    [Fact]
    public async Task AShelfHoldingMoreThanTheRegister_SaysToFindTheMovement()
    {
        var world = await BuildWorldAsync(onHandQuantity: 120m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        var mismatch = Assert.Single(result.Value.Mismatches);
        Assert.Equal(-20m, mismatch.Difference);
        Assert.Contains("find the movement", mismatch.Explanation);
    }

    [Fact]
    public async Task AStatementTheShelfAgreesWith_ReportsItselfReconciled()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var result = await Statement().Handle(
            new ControlledPeriodStatementQuery(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.Empty(result.Value.Mismatches);
        Assert.True(result.Value.IsReconciled);
    }

    // ---- The export record -----------------------------------------------------------------------

    /// <summary>
    /// A row count says two exports were the same size. A digest says they were the same export —
    /// which is the only thing that answers "is this file the one your system issued?".
    /// </summary>
    [Fact]
    public async Task ExportingTheStatement_RecordsWhoRangeFormatAndAHash()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var result = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(64, result.Value.ContentHash.Length);
        Assert.Contains("Opening,Received", result.Value.Content);

        _fixture.DbContext.ChangeTracker.Clear();

        var record = await _fixture.DbContext.ControlledAccessRecords.AsNoTracking()
            .FirstAsync(r => r.Kind == ControlledAccessKind.RegisterExport);

        Assert.Equal(_currentUser.UserId, record.UserId);
        Assert.Equal(PeriodStart, record.FromDate);
        Assert.Equal(PeriodEnd, record.ToDate);
        Assert.Equal("CSV", record.Format);
        Assert.Equal(result.Value.ContentHash, record.ContentHash);
        Assert.Equal(1, record.RowCount);
    }

    /// <summary>
    /// Re-running the same period for the same data reproduces the digest. That is what makes an
    /// export re-derivable, and it is why the hash is taken over canonical rows rather than over a
    /// rendering carrying a generation timestamp.
    /// </summary>
    [Fact]
    public async Task ExportingTheSamePeriodTwice_ProducesTheSameHash()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var first = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        // Time passes; the data does not change.
        _clock.UtcNow = _clock.UtcNow.AddDays(3);

        var second = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.Equal(first.Value.ContentHash, second.Value.ContentHash);

        _fixture.DbContext.ChangeTracker.Clear();

        // Two exports, both recorded. An export that reached somebody's laptop and an export that
        // was never recorded must not be the same thing.
        Assert.Equal(2, await _fixture.DbContext.ControlledAccessRecords.AsNoTracking()
            .CountAsync(r => r.Kind == ControlledAccessKind.RegisterExport));
    }

    [Fact]
    public async Task AnExportOfDifferentData_ProducesADifferentHash()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var first = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        await AddEntryAsync(world, ControlledRegisterEntryType.IssueToPatient, 5m, PeriodStart.AddDays(2));

        var second = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.NotEqual(first.Value.ContentHash, second.Value.ContentHash);
    }

    /// <summary>
    /// An export that dropped the mismatches would be a clean-looking document the register does not
    /// support, so they travel with the statement rather than in a separate file.
    /// </summary>
    [Fact]
    public async Task TheExportedContent_CarriesTheMismatches()
    {
        var world = await BuildWorldAsync(onHandQuantity: 70m);

        await AddEntryAsync(world, ControlledRegisterEntryType.Receipt, 100m, PeriodStart.AddDays(1));

        var result = await Export().Handle(
            new ExportControlledPeriodStatementCommand(world.LocationId, PeriodStart, PeriodEnd), CancellationToken.None);

        Assert.Contains("MISMATCH", result.Value.Content);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private async Task AddEntryAsync(
        World world, ControlledRegisterEntryType type, decimal quantity, DateTimeOffset occurredAt, bool second = false)
    {
        var witness = type.RequiresWitness() ? world.WitnessUserId : (Guid?)null;

        _fixture.DbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
            world.LocationId,
            second ? world.SecondConceptId : world.ConceptId,
            second ? world.SecondProductId : world.ProductId,
            type,
            quantity,
            occurredAt,
            world.PerformedByUserId,
            witnessUserId: witness,
            reasonItemId: type.RequiresWitness() ? world.ReasonItemId : null));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<World> BuildWorldAsync(decimal? onHandQuantity = null)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        // The shared seed already creates "controlled-category" (ClinicalCatalogs.Code is unique), so
        // the schedules are added to it rather than to a second catalog of the same name.
        var scheduleCatalogId = await _fixture.DbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == "controlled-category")
            .Select(c => c.Id)
            .FirstAsync();

        var reasonCatalog = ClinicalCatalog.Create(
            "reason-controlled-discrepancy", "Controlled Discrepancy Reasons", null, null, isSystem: true);

        _fixture.DbContext.ClinicalCatalogs.Add(reasonCatalog);

        var scheduleTwo = ClinicalCatalogItem.Create(scheduleCatalogId, "SCH-II", "Schedule II");
        var scheduleThree = ClinicalCatalogItem.Create(scheduleCatalogId, "SCH-III", "Schedule III");
        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "COUNT", "Count correction");

        _fixture.DbContext.ClinicalCatalogItems.AddRange(scheduleTwo, scheduleThree, reason);
        await _fixture.DbContext.SaveChangesAsync();

        var custodian = AppUser.Create(
            "custodian", "hash", PersonName.Create("Cass", "Custody"), ContactInfo.Create("custodian@example.test"));
        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wes", "Witness"), ContactInfo.Create("witness@example.test"));

        _fixture.DbContext.AppUsers.AddRange(custodian, witness);
        _currentUser.UserId = custodian.Id;

        var warehouse = Warehouse.Create("PH-CD", "Controlled Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "CD", "Controlled Room", PharmacyServiceType.Inpatient, warehouse.Id, allowsControlledDrugs: true);
        _fixture.DbContext.PharmacyLocations.Add(location);

        // The schedule is set at construction: the entity refuses a controlled medication without
        // one, because the register and the authorized-location gate both read it.
        var concept = MedicationConcept.Create(
            "MORPH", "Morphine sulfate 10 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: scheduleTwo.Id);

        var secondConcept = MedicationConcept.Create(
            "CODE", "Codeine 30 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: scheduleThree.Id);

        _fixture.DbContext.MedicationConcepts.AddRange(concept, secondConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "MORPH-A", "Morphine 10 mg/mL", item.Id, 1m);
        var secondProduct = MedicationProduct.Create(secondConcept.Id, "CODE-A", "Codeine 30 mg tab", item.Id, 1m);

        _fixture.DbContext.MedicationProducts.AddRange(product, secondProduct);
        await _fixture.DbContext.SaveChangesAsync();

        if (onHandQuantity is { } quantity)
        {
            _fixture.DbContext.StockBalances.Add(StockBalance.Create(
                item.Id, warehouse.Id, null, null, StockStatus.Available, quantity));

            await _fixture.DbContext.SaveChangesAsync();
        }

        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            location.Id, concept.Id, product.Id, secondConcept.Id, secondProduct.Id,
            scheduleTwo.Id, custodian.Id, witness.Id, reason.Id);
    }

    private sealed record World(
        Guid LocationId,
        Guid ConceptId,
        Guid ProductId,
        Guid SecondConceptId,
        Guid SecondProductId,
        Guid ScheduleTwoId,
        Guid PerformedByUserId,
        Guid WitnessUserId,
        Guid ReasonItemId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
