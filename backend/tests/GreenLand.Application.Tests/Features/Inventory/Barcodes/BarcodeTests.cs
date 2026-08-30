using GreenLand.Application.Features.Inventory.Barcodes;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Barcodes;

/// <summary>
/// Covers what a scan is supposed to achieve (spec §26): one read resolves the item, the batch and the
/// expiry, and a recalled or expired batch comes back flagged rather than resolving like any other.
/// </summary>
public class BarcodeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private const char Gs = (char)0x1D;

    private readonly Guid _itemId;

    public BarcodeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AddItemBarcodeCommandHandler AddHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private ResolveScanQueryHandler ResolveHandler() => new(_fixture.DbContext, _clock);

    private async Task RegisterAsync(string code, BarcodeType type = BarcodeType.Ean13, decimal unitsPerScan = 1m)
    {
        var result = await AddHandler().Handle(
            new AddItemBarcodeCommand(_itemId, code, type, unitsPerScan), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> LotAsync(string lotNumber, DateOnly? expiry = null, bool recalled = false)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate: expiry ?? new DateOnly(2030, 1, 1));
        if (recalled)
            lot.BlockForRecall();

        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return lot.Id;
    }

    [Fact]
    public async Task Resolve_FindsTheItemFromAPlainProductCode()
    {
        await RegisterAsync("5901234123457");

        var result = await ResolveHandler().Handle(new ResolveScanQuery("5901234123457"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Resolved);
        Assert.Equal(_itemId, result.Value.ItemId);
    }

    [Fact]
    public async Task Resolve_ReadsItemBatchAndExpiryFromOneGs1Scan()
    {
        await RegisterAsync("07612345678901", BarcodeType.Gs1);
        await LotAsync("ABC123", new DateOnly(2027, 3, 31));

        var result = await ResolveHandler().Handle(
            new ResolveScanQuery($"010761234567890117270331 10ABC123{Gs}".Replace(" ", "")), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.Equal(_itemId, result.Value.ItemId);
        Assert.Equal("ABC123", result.Value.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 31), result.Value.ExpiryDate);
        Assert.NotNull(result.Value.StockLotId);
    }

    [Fact]
    public async Task Resolve_MatchesAThirteenDigitCodeAgainstAFourteenDigitGtin()
    {
        // A GTIN is often printed as a 13-digit EAN with the leading zero dropped.
        await RegisterAsync("7612345678901");

        var result = await ResolveHandler().Handle(
            new ResolveScanQuery("0107612345678901"), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.Equal(_itemId, result.Value.ItemId);
    }

    [Fact]
    public async Task Resolve_FlagsARecalledBatchRatherThanResolvingItSilently()
    {
        await RegisterAsync("07612345678901", BarcodeType.Gs1);
        await LotAsync("BAD1", new DateOnly(2030, 1, 1), recalled: true);

        var result = await ResolveHandler().Handle(
            new ResolveScanQuery($"010761234567890110BAD1{Gs}"), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.True(result.Value.LotIsRecallBlocked);
        Assert.Contains(result.Value.Warnings, w => w.Contains("recall", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Resolve_FlagsAnExpiredBatch()
    {
        await RegisterAsync("07612345678901", BarcodeType.Gs1);
        await LotAsync("OLD1", new DateOnly(2020, 1, 31));

        var result = await ResolveHandler().Handle(
            new ResolveScanQuery($"010761234567890110OLD1{Gs}"), CancellationToken.None);

        Assert.True(result.Value.LotIsExpired);
        Assert.Contains(result.Value.Warnings, w => w.Contains("expired", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Resolve_WarnsWhenTheLabelAndTheRecordDisagreeAboutExpiry()
    {
        await RegisterAsync("07612345678901", BarcodeType.Gs1);
        await LotAsync("ABC123", new DateOnly(2027, 3, 31));

        // The scanned code says a different date from the one on record: one of them is wrong.
        var result = await ResolveHandler().Handle(
            new ResolveScanQuery($"010761234567890117280930 10ABC123{Gs}".Replace(" ", "")), CancellationToken.None);

        Assert.Contains(result.Value.Warnings, w => w.Contains("does not match", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Resolve_WarnsWhenTheScannedBatchIsNotOnRecord()
    {
        await RegisterAsync("07612345678901", BarcodeType.Gs1);

        var result = await ResolveHandler().Handle(
            new ResolveScanQuery($"010761234567890110GHOST{Gs}"), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.Null(result.Value.StockLotId);
        Assert.Contains(result.Value.Warnings, w => w.Contains("not on record", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Resolve_ReturnsUnresolvedRatherThanFailingForAnUnknownCode()
    {
        // An unrecognised scan is an ordinary outcome at a scanner, not an error.
        var result = await ResolveHandler().Handle(new ResolveScanQuery("0000000000000"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Resolved);
        Assert.Null(result.Value.ItemId);
    }

    [Fact]
    public async Task Resolve_RefusesAnEmptyScan()
    {
        var result = await ResolveHandler().Handle(new ResolveScanQuery("   "), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Scan.Empty", result.FirstError.Code);
    }

    [Fact]
    public async Task Resolve_ReportsTheCartonPackSizeSoAReceiptIsNotBookedAsOne()
    {
        await RegisterAsync("10761234567890", BarcodeType.Ean13, unitsPerScan: 24m);

        var result = await ResolveHandler().Handle(new ResolveScanQuery("10761234567890"), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.Equal(24m, result.Value.UnitsPerScan);
    }

    [Fact]
    public async Task Resolve_FallsBackToTheLegacyItemLevelBarcode()
    {
        // Items registered before this feature carry their code on the item itself, with no row in
        // ItemBarcodes at all.
        var legacy = Item.Create(
            "ITEM-LEGACY", "Legacy Item",
            (await _fixture.DbContext.ItemCategories.AsNoTracking().FirstAsync()).Id,
            (await _fixture.DbContext.UnitsOfMeasure.AsNoTracking().FirstAsync()).Id,
            barcode: "LEGACY-123");
        _fixture.DbContext.Items.Add(legacy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ResolveHandler().Handle(new ResolveScanQuery("LEGACY-123"), CancellationToken.None);

        Assert.True(result.Value.Resolved);
        Assert.Equal(legacy.Id, result.Value.ItemId);
    }

    [Fact]
    public async Task Register_RefusesACodeAlreadyBelongingToAnotherItem()
    {
        await RegisterAsync("5901234123457");

        var other = Item.Create("ITEM2", "Item Two",
            (await _fixture.DbContext.ItemCategories.AsNoTracking().FirstAsync()).Id,
            (await _fixture.DbContext.UnitsOfMeasure.AsNoTracking().FirstAsync()).Id);
        _fixture.DbContext.Items.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AddHandler().Handle(
            new AddItemBarcodeCommand(other.Id, "5901234123457"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Barcode.AlreadyRegistered", result.FirstError.Code);
    }

    [Fact]
    public async Task Register_LeavesOnlyOnePrimaryPerItem()
    {
        await AddHandler().Handle(new AddItemBarcodeCommand(_itemId, "CODE-1", IsPrimary: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await AddHandler().Handle(new AddItemBarcodeCommand(_itemId, "CODE-2", IsPrimary: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var primaries = await _fixture.DbContext.ItemBarcodes.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.IsPrimary)
            .ToListAsync();

        Assert.Single(primaries);
        Assert.Equal("CODE-2", primaries[0].Code);
    }

    [Fact]
    public async Task Deactivated_CodesNoLongerResolve()
    {
        await RegisterAsync("5901234123457");

        var barcode = await _fixture.DbContext.ItemBarcodes.AsNoTracking().SingleAsync();
        Assert.True((await new DeactivateItemBarcodeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DeactivateItemBarcodeCommand(barcode.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ResolveHandler().Handle(new ResolveScanQuery("5901234123457"), CancellationToken.None);

        Assert.False(result.Value.Resolved);

        // The row survives, so history booked against it can still be read.
        Assert.Equal(1, await _fixture.DbContext.ItemBarcodes.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task LabelTemplate_RefusesAGs1StockLabelThatCarriesNeitherLotNorExpiry()
    {
        var result = await new CreateLabelTemplateCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new CreateLabelTemplateCommand(
                    "STK-PLAIN", "Plain stock label", LabelPurpose.StockLabel, LabelSymbology.Gs1DataMatrix, 50m, 30m),
                CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Label.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task LabelTemplate_DefaultsAreScopedToTheirPurpose()
    {
        var handler = new CreateLabelTemplateCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var stock = await handler.Handle(
            new CreateLabelTemplateCommand("STK", "Stock", LabelPurpose.StockLabel,
                LabelSymbology.Gs1DataMatrix, 50m, 30m, IncludeLotNumber: true, IncludeExpiryDate: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var location = await handler.Handle(
            new CreateLabelTemplateCommand("LOC", "Location", LabelPurpose.LocationLabel,
                LabelSymbology.Code128, 60m, 20m),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var setDefault = new SetDefaultLabelTemplateCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await setDefault.Handle(new SetDefaultLabelTemplateCommand(stock.Value), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await setDefault.Handle(new SetDefaultLabelTemplateCommand(location.Value), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // A stock label and a location label are never interchangeable, so both stay default.
        var defaults = await _fixture.DbContext.LabelTemplates.AsNoTracking().Where(t => t.IsDefault).ToListAsync();
        Assert.Equal(2, defaults.Count);
    }

    [Fact]
    public async Task LabelTemplate_ReplacesThePreviousDefaultForTheSamePurpose()
    {
        var handler = new CreateLabelTemplateCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var first = await handler.Handle(
            new CreateLabelTemplateCommand("LOC-A", "Location A", LabelPurpose.LocationLabel,
                LabelSymbology.Code128, 60m, 20m),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await handler.Handle(
            new CreateLabelTemplateCommand("LOC-B", "Location B", LabelPurpose.LocationLabel,
                LabelSymbology.Code128, 70m, 25m),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var setDefault = new SetDefaultLabelTemplateCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await setDefault.Handle(new SetDefaultLabelTemplateCommand(first.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await setDefault.Handle(new SetDefaultLabelTemplateCommand(second.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var defaults = await _fixture.DbContext.LabelTemplates.AsNoTracking().Where(t => t.IsDefault).ToListAsync();
        Assert.Equal(second.Value, Assert.Single(defaults).Id);
    }

    public void Dispose() => _fixture.Dispose();
}
