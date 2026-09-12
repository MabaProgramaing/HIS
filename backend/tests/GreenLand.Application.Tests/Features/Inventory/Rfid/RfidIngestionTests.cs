using GreenLand.Application.Features.Inventory.Rfid;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Rfid;

/// <summary>
/// Registering tags and taking reads off a portal.
///
/// The behaviour worth pinning is what ingestion deliberately does <b>not</b> do. A portal sees a tag
/// because a trolley went past, because someone carried a box through, or because an over-powered
/// antenna reached through a wall — so a read records an observation and moves the tag's "last seen",
/// and never posts a stock movement. A system that transferred stock on every read would fill the
/// ledger with movements that never happened, and the ledger is the one thing that has to stay true.
/// </summary>
public class RfidIngestionTests : IDisposable
{
    private const string PublishedSgtin = "3074257BF7194E4000001A85"; // GTIN 80614141123458, serial 6789

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public RfidIngestionTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        item.SetGlobalIdentifiers("80614141123458");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RegisterRfidTagCommandHandler RegisterHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private IngestRfidReadsCommandHandler IngestHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private ResolveEpcQueryHandler ResolveHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Registering_a_tag_decodes_its_epc_once()
    {
        var result = await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var tag = await _fixture.DbContext.RfidTags.AsNoTracking().SingleAsync();

        Assert.Equal(EpcScheme.Sgtin96, tag.Scheme);
        Assert.Equal("80614141123458", tag.DecodedGtin);
        Assert.Equal("6789", tag.DecodedSerial);
    }

    /// <summary>
    /// The GTIN on the tag and the GTIN on the item are the same key, so the binding is derivable and
    /// making somebody type it again is an invitation to bind a tag to the wrong product.
    /// </summary>
    [Fact]
    public async Task Registering_a_tag_binds_it_to_the_item_whose_gtin_it_carries()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);

        var tag = await _fixture.DbContext.RfidTags.AsNoTracking().SingleAsync();

        Assert.Equal(_itemId, tag.ItemId);
    }

    /// <summary>An EPC identifies one physical tag, so a second registration is a cloned tag or a mistake.</summary>
    [Fact]
    public async Task Registering_the_same_epc_twice_is_refused()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);

        var second = await RegisterHandler().Handle(
            new RegisterRfidTagCommand(PublishedSgtin.ToLowerInvariant()), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Rfid.EpcAlreadyRegistered", second.FirstError.Code);
    }

    /// <summary>The whole point of this test: reads observe, they do not transact.</summary>
    [Fact]
    public async Task Ingesting_reads_does_not_move_any_stock()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await IngestHandler().Handle(
            new IngestRfidReadsCommand(
                "DOCK-1",
                [new RfidReadInput(PublishedSgtin, _clock.UtcNow)],
                _warehouseId),
            CancellationToken.None);

        Assert.Empty(await _fixture.DbContext.InventoryTransactions.AsNoTracking().ToListAsync());
        Assert.Empty(await _fixture.DbContext.StockBalances.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Ingesting_a_read_records_where_the_tag_was_last_seen()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var seenAt = _clock.UtcNow.AddMinutes(5);

        await IngestHandler().Handle(
            new IngestRfidReadsCommand("DOCK-1", [new RfidReadInput(PublishedSgtin, seenAt)], _warehouseId),
            CancellationToken.None);

        var tag = await _fixture.DbContext.RfidTags.AsNoTracking().SingleAsync();

        Assert.Equal(seenAt, tag.LastSeenAt);
        Assert.Equal(_warehouseId, tag.LastSeenWarehouseId);
    }

    /// <summary>
    /// Readers buffer, so reads arrive out of order. An older sighting overwriting a newer one makes a
    /// tag walk backwards through the building, and nothing about the data would look wrong.
    /// </summary>
    [Fact]
    public async Task An_older_read_does_not_overwrite_a_newer_sighting()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var newer = _clock.UtcNow.AddMinutes(10);
        var older = _clock.UtcNow.AddMinutes(1);

        await IngestHandler().Handle(
            new IngestRfidReadsCommand("DOCK-1", [new RfidReadInput(PublishedSgtin, newer)], _warehouseId),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        await IngestHandler().Handle(
            new IngestRfidReadsCommand("DOCK-2", [new RfidReadInput(PublishedSgtin, older)], null),
            CancellationToken.None);

        var tag = await _fixture.DbContext.RfidTags.AsNoTracking().SingleAsync();

        Assert.Equal(newer, tag.LastSeenAt);
        Assert.Equal(_warehouseId, tag.LastSeenWarehouseId);

        // The late read is still recorded -- it happened, and the log is the log.
        Assert.Equal(2, await _fixture.DbContext.RfidReads.AsNoTracking().CountAsync());
    }

    /// <summary>
    /// A reader cannot re-send one read out of a batch, so rejecting the batch for one bad line loses
    /// the good ones too. Each line stands or falls alone.
    /// </summary>
    [Fact]
    public async Task One_bad_line_does_not_reject_the_batch()
    {
        await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await IngestHandler().Handle(
            new IngestRfidReadsCommand(
                "DOCK-1",
                [
                    new RfidReadInput(PublishedSgtin, _clock.UtcNow),
                    new RfidReadInput("NOT-HEX", _clock.UtcNow),
                    new RfidReadInput("3174257BF4499602D2000000", _clock.UtcNow),
                ],
                _warehouseId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Accepted);
        Assert.Equal(1, result.Value.Rejected);
        Assert.Single(result.Value.Errors);
    }

    /// <summary>
    /// An unregistered tag reading at a hospital door is the case the system should be loudest about,
    /// so the read is kept and counted rather than dropped on the floor.
    /// </summary>
    [Fact]
    public async Task A_read_from_an_unregistered_tag_is_kept_and_flagged()
    {
        var result = await IngestHandler().Handle(
            new IngestRfidReadsCommand("DOCK-1", [new RfidReadInput(PublishedSgtin, _clock.UtcNow)], _warehouseId),
            CancellationToken.None);

        Assert.Equal(1, result.Value.Accepted);
        Assert.Equal(1, result.Value.UnknownTags);

        var read = await _fixture.DbContext.RfidReads.AsNoTracking().SingleAsync();

        Assert.True(read.IsUnknownTag);
        Assert.Null(read.RfidTagId);
    }

    /// <summary>
    /// A supplier's own tag on stock the hospital catalogues resolves to the product through the GTIN,
    /// even though nobody here registered the tag.
    /// </summary>
    [Fact]
    public async Task An_unregistered_epc_still_resolves_to_the_item_through_its_gtin()
    {
        var result = await ResolveHandler().Handle(new ResolveEpcQuery(PublishedSgtin), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Registered);
        Assert.Equal(_itemId, result.Value.ItemId);
        Assert.Contains(result.Value.Warnings, w => w.Contains("No tag is registered", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Resolving_a_retired_tag_says_so()
    {
        var registered = await RegisterHandler().Handle(new RegisterRfidTagCommand(PublishedSgtin), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await new RetireRfidTagCommandHandler(_fixture.UnitOfWork)
            .Handle(new RetireRfidTagCommand(registered.Value), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ResolveHandler().Handle(new ResolveEpcQuery(PublishedSgtin), CancellationToken.None);

        Assert.Contains(result.Value.Warnings, w => w.Contains("retired", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_epc_that_is_not_hexadecimal_is_refused()
    {
        var result = await RegisterHandler().Handle(new RegisterRfidTagCommand("not an epc"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Rfid.InvalidEpc", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
