using System.Text.Json;
using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Application.Features.Billing.InventoryPosting.Commands.ReplayInventoryCostEvents;
using GreenLand.Application.Features.Billing.InventoryPosting.Queries.ListUnpostedInventoryCostEvents;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.InventoryPosting;

/// <summary>
/// The bridge skips a movement, quietly and by design, while bookkeeping is unconfigured -- and nothing
/// ever brings it back, because its outbox row is already Published. Replay is that missing return trip.
/// What matters: it books exactly what a live posting would have, never books anything twice, and
/// refuses to guess at events too old to say what kind of movement they were.
/// </summary>
public class ReplayInventoryCostEventsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly RecordingSender _sender = new();
    private readonly Guid _assetAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _itemId = Guid.NewGuid();

    public ReplayInventoryCostEventsTests()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(asset, grni);

        var year = FiscalYear.Create("FY2026", "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(FiscalPeriod.Create(year.Id, "2026-09", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _assetAccountId = asset.Id;
        _grniAccountId = grni.Id;
    }

    private void MapAccounts()
    {
        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, _assetAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, _grniAccountId));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid AddCostEvent(
        string direction, string? transactionType = null, bool published = true, int day = 15)
    {
        var payload = new Dictionary<string, string>
        {
            ["warehouseId"] = Guid.NewGuid().ToString(),
            ["quantity"] = "10",
            ["unitCost"] = "2.5",
            ["direction"] = direction,
            ["currencyCode"] = "USD",
        };

        if (transactionType is not null)
            payload["transactionType"] = transactionType;

        var eventId = Guid.NewGuid();
        var message = OutboxMessage.Create(
            eventId, InventoryEventTypes.InventoryCostPosted, 1, "Item", _itemId, Guid.NewGuid(),
            JsonSerializer.Serialize(payload), new DateTimeOffset(2026, 9, day, 10, 0, 0, TimeSpan.Zero));

        if (published)
            message.MarkPublished(DateTimeOffset.UtcNow);

        _fixture.DbContext.OutboxMessages.Add(message);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return eventId;
    }

    private ReplayInventoryCostEventsCommandHandler Handler() =>
        new(_fixture.DbContext, _sender,
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<InventoryCostToJournalHandler>.Instance);

    private async Task<ReplayInventoryCostEventsResult> ReplayAsync()
    {
        var result = await Handler().Handle(new ReplayInventoryCostEventsCommand(), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task AnEventSkippedForWantOfAccounts_IsBookedOnceTheyAreMapped()
    {
        var eventId = AddCostEvent("Received", "Receipt");

        var before = await ReplayAsync();
        Assert.Equal(1, before.Examined);
        Assert.Equal(0, before.Posted);
        Assert.Equal(1, before.StillSkipped);
        Assert.Empty(_sender.JournalEntries);

        MapAccounts();

        var after = await ReplayAsync();
        Assert.Equal(1, after.Posted);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.Equal(eventId, entry.SourceId);
        Assert.Equal(_assetAccountId, Assert.Single(entry.Lines, l => l.DebitAmount > 0).AccountId);
        Assert.Equal(_grniAccountId, Assert.Single(entry.Lines, l => l.CreditAmount > 0).AccountId);
    }

    /// <summary>The property everything else leans on: running it again must never double the books.</summary>
    [Fact]
    public async Task ReplayingAgain_BooksNothingTwice()
    {
        MapAccounts();
        AddCostEvent("Received", "Receipt");

        await ReplayAsync();
        var second = await ReplayAsync();

        Assert.Equal(0, second.Examined);
        Assert.Single(_sender.JournalEntries);
    }

    [Fact]
    public async Task AnEventThatWasBookedLive_IsNotConsideredAgain()
    {
        MapAccounts();
        var eventId = AddCostEvent("Received", "Receipt");

        // What the live bridge leaves behind once it has booked an event.
        _fixture.DbContext.InboxMessages.Add(InboxMessage.Create(
            eventId.ToString(), InventoryCostToJournalHandler.InboxSource, InventoryEventTypes.InventoryCostPosted,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReplayAsync();

        Assert.Equal(0, result.Examined);
        Assert.Empty(_sender.JournalEntries);
    }

    /// <summary>
    /// An outbound event from before the transaction type was carried cannot say whether it was consumption,
    /// a write-off or a receipt void. Guessing consumption would misstate the ledger, so it is left alone.
    /// </summary>
    [Fact]
    public async Task AnOutboundEventThatCannotBeClassified_IsLeftAlone()
    {
        MapAccounts();
        AddCostEvent("Issued", transactionType: null);

        var result = await ReplayAsync();

        Assert.Equal(1, result.Examined);
        Assert.Equal(1, result.NotReplayable);
        Assert.Equal(0, result.Posted);
        Assert.Empty(_sender.JournalEntries);
    }

    /// <summary>A receipt is unambiguous whether or not the type was recorded.</summary>
    [Fact]
    public async Task AnOldReceiptWithNoTransactionType_StillReplays()
    {
        MapAccounts();
        AddCostEvent("Received", transactionType: null);

        var result = await ReplayAsync();

        Assert.Equal(1, result.Posted);
        Assert.Single(_sender.JournalEntries);
    }

    [Fact]
    public async Task EventsStillPendingOrFailed_AreNotTouched_TheDispatcherOwnsThem()
    {
        MapAccounts();
        AddCostEvent("Received", "Receipt", published: false);

        var result = await ReplayAsync();

        Assert.Equal(0, result.Examined);
        Assert.Empty(_sender.JournalEntries);
    }

    [Fact]
    public async Task AnEventWhosePeriodIsNotOpen_StaysSkipped_AndIsCounted()
    {
        MapAccounts();
        AddCostEvent("Received", "Receipt", day: 15);   // September is open

        var march = OutboxMessage.Create(
            Guid.NewGuid(), InventoryEventTypes.InventoryCostPosted, 1, "Item", _itemId, Guid.NewGuid(),
            JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["warehouseId"] = Guid.NewGuid().ToString(), ["quantity"] = "1", ["unitCost"] = "1",
                ["direction"] = "Received", ["currencyCode"] = "USD", ["transactionType"] = "Receipt",
            }),
            new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));   // no period covers March

        march.MarkPublished(DateTimeOffset.UtcNow);
        _fixture.DbContext.OutboxMessages.Add(march);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReplayAsync();

        Assert.Equal(2, result.Examined);
        Assert.Equal(1, result.Posted);
        Assert.Equal(1, result.StillSkipped);
    }

    [Fact]
    public async Task TheListing_SaysWhichEventsCanBeReplayed()
    {
        AddCostEvent("Received", "Receipt");
        AddCostEvent("Issued", transactionType: null);
        AddCostEvent("Issued", "DisposalOut");

        var result = await new ListUnpostedInventoryCostEventsQueryHandler(_fixture.DbContext)
            .Handle(new ListUnpostedInventoryCostEventsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Total);
        Assert.Equal(2, result.Value.Replayable);
        Assert.Single(result.Value.Events, e => !e.Replayable);
    }

    public void Dispose() => _fixture.Dispose();
}
