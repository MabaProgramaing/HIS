using GreenLand.Application.Features.Inventory.Rfid;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Rfid;

/// <summary>
/// The tag and read listings the RFID screen is built on.
///
/// On Postgres because both order by a DateTimeOffset — when a tag was assigned, when a read
/// happened — and SQLite cannot translate that at all (see SqliteDateTimeOffsetProbeTests). Sorting
/// client-side instead would mean loading every read a reader estate has ever produced to show the
/// newest twenty.
/// </summary>
public class RfidQueryTests : IAsyncLifetime
{
    private const string TagA = "3074257BF7194E4000001A85";
    private const string TagB = "30340789000C0E400000162E";

    private readonly PostgresFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _warehouseId;

    public RfidQueryTests()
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

        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// Registers a tag and, where the test cares about ordering, stamps when it was assigned.
    /// <see cref="FakeDateTimeProvider"/> returns real time, and two registrations a microsecond apart
    /// would make an ordering assertion pass or fail on machine speed.
    /// </summary>
    private async Task RegisterAsync(string epc, DateTimeOffset? assignedAt = null)
    {
        await new RegisterRfidTagCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new RegisterRfidTagCommand(epc), CancellationToken.None);

        if (assignedAt is not { } stamp)
            return;

        var tag = _fixture.DbContext.RfidTags.Local.Single(t => t.Epc == epc);
        _fixture.DbContext.Entry(tag).Property(nameof(RfidTag.AssignedAt)).CurrentValue = stamp;
        await _fixture.DbContext.SaveChangesAsync();
    }

    private async Task IngestAsync(string readerCode, params (string Epc, DateTimeOffset At)[] reads) =>
        await new IngestRfidReadsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new IngestRfidReadsCommand(
                    readerCode,
                    reads.Select(r => new RfidReadInput(r.Epc, r.At)).ToList(),
                    _warehouseId),
                CancellationToken.None);

    [RequiresPostgresFact]
    public async Task Tags_are_listed_newest_first()
    {
        var earlier = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

        await RegisterAsync(TagA, earlier);
        _fixture.DbContext.ChangeTracker.Clear();

        await RegisterAsync(TagB, earlier.AddHours(1));
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListRfidTagsQueryHandler(_fixture.DbContext)
            .Handle(new ListRfidTagsQuery(), CancellationToken.None);

        Assert.Equal([TagB, TagA], result.Value.Select(t => t.Epc));
    }

    [RequiresPostgresFact]
    public async Task Tags_can_be_searched_by_the_gtin_their_epc_decodes_to()
    {
        await RegisterAsync(TagA);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListRfidTagsQueryHandler(_fixture.DbContext)
            .Handle(new ListRfidTagsQuery(Search: "80614141123458"), CancellationToken.None);

        Assert.Equal(TagA, Assert.Single(result.Value).Epc);
    }

    [RequiresPostgresFact]
    public async Task Reads_are_listed_newest_first()
    {
        await RegisterAsync(TagA);
        _fixture.DbContext.ChangeTracker.Clear();

        // Whole seconds, not DateTimeOffset.UtcNow: Postgres timestamptz keeps microseconds, .NET keeps
        // 100-nanosecond ticks, and comparing an un-round-tripped value against a stored one fails on
        // digits neither the query nor the ordering has any opinion about.
        var early = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
        var late = early.AddHours(2);

        await IngestAsync("DOCK-1", (TagA, early), (TagA, late));
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListRfidReadsQueryHandler(_fixture.DbContext)
            .Handle(new ListRfidReadsQuery(), CancellationToken.None);

        Assert.Equal([late, early], result.Value.Select(r => r.ReadAt));
    }

    /// <summary>
    /// The filter that earns its keep: an unregistered tag reading at a hospital door is the thing
    /// worth looking at, and it is buried in ordinary traffic without a way to isolate it.
    /// </summary>
    [RequiresPostgresFact]
    public async Task Reads_can_be_narrowed_to_unregistered_tags()
    {
        await RegisterAsync(TagA);
        _fixture.DbContext.ChangeTracker.Clear();

        await IngestAsync("DOCK-1", (TagA, _clock.UtcNow), (TagB, _clock.UtcNow));
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListRfidReadsQueryHandler(_fixture.DbContext)
            .Handle(new ListRfidReadsQuery(UnknownTagsOnly: true), CancellationToken.None);

        Assert.Equal(TagB, Assert.Single(result.Value).Epc);
    }

    /// <summary>A reader estate has no natural end, so the page size is capped rather than trusted.</summary>
    [RequiresPostgresFact]
    public async Task The_read_page_size_is_capped_server_side()
    {
        await RegisterAsync(TagA);
        _fixture.DbContext.ChangeTracker.Clear();

        await IngestAsync(
            "DOCK-1",
            Enumerable.Range(0, 5).Select(i => (TagA, _clock.UtcNow.AddMinutes(i))).ToArray());

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListRfidReadsQueryHandler(_fixture.DbContext)
            .Handle(new ListRfidReadsQuery(Take: 2), CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
