using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.InventoryPosting;

/// <summary>
/// The same inventory cost cannot reach a hospital's general ledger twice (HIS-223).
///
/// <para>
/// <b>The seam, which stays open on purpose.</b> <c>InventoryCostToJournalHandler</c> commits the journal
/// entry in one transaction and marks the inbox row in a <i>separate</i> save. Its own doc comment explains
/// why — <i>"MarkProcessedAsync only adds the inbox row; without a save it is never persisted and the guard
/// silently stops guarding. The journal entry commits in its own transaction via the pipeline, so this save
/// is separate by necessity."</i> A crash, kill or cancellation between the two leaves the posting made and
/// the message unmarked, and a re-drive processes it again. This task does not close that seam; it makes it
/// <b>harmless</b>.
/// </para>
///
/// <para>
/// <b>What was actually missing was one line.</b> The command already carried the key: HIS-182 moved this
/// handler onto <c>CreateSystemJournalEntryCommand</c> and passed <c>SourceId: message.EventId</c>, so the
/// outbox event id — a natural idempotency key — was stored on every system-derived entry. And
/// <c>JournalEntryConfiguration</c> indexed the pair. <b>Indexed, not unique</b>, in a file whose previous
/// line is <c>HasIndex(e =&gt; e.Number).IsUnique()</c>. So a duplicate was <b>detectable after the fact and
/// not prevented</b> — the worst of the three states, because the index makes it look handled.
/// </para>
///
/// <para>
/// <b>And it was invisible by eye.</b> The description this handler builds is
/// <c>"Inventory {direction}: item {ItemId}"</c>, identical for the same item moving the same way on the
/// same day, so a second entry looked exactly like a legitimate one and surfaced at reconciliation weeks
/// later rather than at the time.
/// </para>
/// </summary>
public sealed class InventoryCostToJournalIdempotencyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly ServiceProvider _provider;

    private readonly Guid _assetAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _itemId = Guid.NewGuid();
    private readonly Guid _warehouseId = Guid.NewGuid();
    private readonly Guid _periodId;

    public InventoryCostToJournalIdempotencyTests()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(asset, grni);
        _assetAccountId = asset.Id;
        _grniAccountId = grni.Id;

        var year = FiscalYear.Create("FY2026", "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);

        var period = FiscalPeriod.Create(year.Id, "2026-09", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        _fixture.DbContext.FiscalPeriods.Add(period);
        _periodId = period.Id;

        _fixture.DbContext.Currencies.Add(Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true));

        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, _assetAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, _grniAccountId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        // The real pipeline, for the same reason InventoryCostToJournalAuthorizationTests builds it: a
        // RecordingSender double would replace the very handler whose guard is under test.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICurrentUserService>(_currentUser);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreateJournalEntryCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
        });

        _provider = services.BuildServiceProvider();

        _currentUser.UserId = Guid.NewGuid();
        _currentUser.IsAuthenticated = true;
        _currentUser.GrantedPermissions = null;
    }

    private ISender Sender => _provider.GetRequiredService<ISender>();

    private InventoryCostToJournalHandler Bridge() =>
        new(_fixture.DbContext,
            Sender,
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<InventoryCostToJournalHandler>.Instance);

    /// <summary>
    /// One event, reusable — the point of every test here. <c>IntegrationEvent.Id</c> becomes the message id
    /// and the <c>SourceId</c>, so handing the <i>same</i> notification to the bridge twice is exactly what a
    /// re-drive after a crash between the two saves looks like.
    /// </summary>
    private IntegrationEventNotification CostEvent(Guid? eventId = null) =>
        new(new IntegrationEvent(
            eventId ?? Guid.NewGuid(),
            InventoryEventTypes.InventoryCostPosted,
            SchemaVersion: 1,
            OccurredAt: new DateTimeOffset(2026, 9, 15, 10, 0, 0, TimeSpan.Zero),
            AggregateType: "Item",
            AggregateId: _itemId,
            CorrelationId: Guid.NewGuid(),
            Payload: new Dictionary<string, string>
            {
                ["warehouseId"] = _warehouseId.ToString(),
                ["quantity"] = "10",
                ["unitCost"] = "2.5",
                ["resultingAverageUnitCost"] = "2.5",
                ["currencyCode"] = "JOD",
                ["direction"] = nameof(InventoryCostDirection.Received),
            }));

    private async Task<List<JournalEntry>> PostedEntriesAsync()
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.JournalEntries.AsNoTracking()
            .Where(e => e.SourceType == InventoryPostingSource.SourceType)
            .ToListAsync();
    }

    private async Task<bool> MarkedProcessedAsync(Guid eventId)
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.InboxMessages.AsNoTracking()
            .AnyAsync(m => m.MessageId == eventId.ToString());
    }

    /// <summary>
    /// The crash this task is about, reproduced exactly: <b>the entry committed and the inbox row was never
    /// written.</b> Posting the entry through the same command the bridge sends, with the same
    /// <c>SourceId</c>, and then stopping — which is what a kill, a pod eviction or a cancelled token
    /// between the two saves leaves behind.
    ///
    /// <para>
    /// Deliberately <i>not</i> done by posting normally and deleting the inbox row afterwards. That was the
    /// first attempt and it fails for an unrelated reason: <c>InboxMessage</c> is an <c>AuditableEntity</c>,
    /// so <c>Remove</c> is a <b>soft</b> delete, and the unique index on <c>(Source, MessageId)</c> is not
    /// filtered on <c>IsDeleted</c> — the soft-deleted row is invisible to the guard and still occupies the
    /// key, so re-marking collides. Recorded as a follow-up; it is not this task's defect, and the state it
    /// produces is not the state a crash produces.
    /// </para>
    /// </summary>
    private async Task<Guid> PostWithoutMarkingAsync()
    {
        var eventId = Guid.NewGuid();

        var posted = await Sender.Send(SystemEntry(eventId));
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);

        // The state a crash leaves: one entry, no inbox row.
        Assert.Single(await PostedEntriesAsync());
        Assert.False(await MarkedProcessedAsync(eventId));

        return eventId;
    }

    // ---- (a) the duplicate is refused -----------------------------------------------------------------

    [Fact]
    public async Task ASecondCommandWithTheSameSourceReference_CannotCreateASecondRow()
    {
        var eventId = Guid.NewGuid();

        var first = await Sender.Send(SystemEntry(eventId));
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var second = await Sender.Send(SystemEntry(eventId));

        Assert.True(second.IsFailure);
        Assert.Equal(CreateSystemJournalEntryCommandHandler.DuplicateSourceReferenceErrorCode, second.FirstError.Code);
        Assert.Single(await PostedEntriesAsync());
    }

    [Fact]
    public async Task ADifferentSourceId_StillPosts()
    {
        // The control. Without it, a guard that refused everything would pass the test above.
        Assert.True((await Sender.Send(SystemEntry(Guid.NewGuid()))).IsSuccess);
        Assert.True((await Sender.Send(SystemEntry(Guid.NewGuid()))).IsSuccess);

        Assert.Equal(2, (await PostedEntriesAsync()).Count);
    }

    // ---- (b) manual entries keep working, which a naive IsUnique() would break ------------------------

    [Fact]
    public async Task TwoManualEntriesWithNoSourceReference_BothSucceed()
    {
        // This is the reason the index is FILTERED rather than merely unique. A hand-written entry leaves
        // SourceType and SourceId null, and there are as many of those as a finance team types. Asserted
        // twice over -- two entries, then a third -- because "the second one worked" and "any number work"
        // are different claims and only the second is the one that matters here.
        Assert.True((await Sender.Send(ManualEntry("Depreciation, September"))).IsSuccess);
        Assert.True((await Sender.Send(ManualEntry("Accrual, September"))).IsSuccess);
        Assert.True((await Sender.Send(ManualEntry("Reclass, September"))).IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var manual = await _fixture.DbContext.JournalEntries.AsNoTracking()
            .Where(e => e.SourceType == null)
            .ToListAsync();

        Assert.Equal(3, manual.Count);
        Assert.All(manual, e => Assert.Null(e.SourceId));
    }

    [Fact]
    public async Task AManualEntryAndASystemEntry_DoNotCollide()
    {
        Assert.True((await Sender.Send(ManualEntry("Depreciation, September"))).IsSuccess);
        Assert.True((await Sender.Send(SystemEntry(Guid.NewGuid()))).IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(2, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task AReversalMayReuseTheSourceReferenceOfTheEntryItReverses()
    {
        // The clause the first version of this constraint was missing, and the reason the filter has two.
        // CreateReversal copies the original's SourceType and SourceId on purpose -- spec §158 wants the
        // reversing entry traceable to the same business document -- so an original and its reversal
        // legitimately share the pair. A unique index that did not exempt reversals broke cancelling a
        // supplier payment, a customer payment, a credit note and a debit note; those four handlers have
        // tests, and they are what caught it rather than a review.
        var sourceId = Guid.NewGuid();

        var posted = await Sender.Send(SystemEntry(sourceId));
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);

        var original = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .SingleAsync(e => e.Id == posted.Value);
        // Draft -> PendingApproval -> Approved -> Posted, because CreateReversal refuses an original that
        // is not Posted and the lifecycle has no shortcut.
        original.SubmitForApproval();
        original.Approve();
        original.Post(new DateTimeOffset(2026, 9, 16, 9, 0, 0, TimeSpan.Zero));

        var reversal = JournalEntry.CreateReversal(
            original,
            id => $"JE-REV-{id.ToString()[^8..].ToUpperInvariant()}",
            _periodId,
            new DateOnly(2026, 9, 16));

        _fixture.DbContext.JournalEntries.Add(reversal);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var both = await PostedEntriesAsync();

        Assert.Equal(2, both.Count);
        Assert.Single(both, e => e.ReversalOfJournalEntryId == original.Id);
        Assert.All(both, e => Assert.Equal(sourceId, e.SourceId));
    }

    // ---- (c) the re-drive is marked processed, so the message stops coming back -----------------------

    [Fact]
    public async Task ARedriveAfterTheCrash_PostsNothingAndMarksTheMessageProcessed()
    {
        // The whole defect, end to end. Before this change the second Handle posted a SECOND journal entry
        // into the general ledger; now it recognises the posting that is already there.
        var eventId = await PostWithoutMarkingAsync();

        await Bridge().Handle(CostEvent(eventId), CancellationToken.None);

        Assert.Single(await PostedEntriesAsync());

        // And marked, which is the half that stops the loop. The failure path in this handler deliberately
        // does NOT mark, so that a genuine rejection stays re-drivable -- a duplicate taking that path would
        // be refused and re-driven forever.
        Assert.True(await MarkedProcessedAsync(eventId));
    }

    [Fact]
    public async Task AThirdAndFourthRedrive_ChangeNothingEither()
    {
        var eventId = await PostWithoutMarkingAsync();

        await Bridge().Handle(CostEvent(eventId), CancellationToken.None);
        await Bridge().Handle(CostEvent(eventId), CancellationToken.None);
        await Bridge().Handle(CostEvent(eventId), CancellationToken.None);

        Assert.Single(await PostedEntriesAsync());
        Assert.True(await MarkedProcessedAsync(eventId));
    }

    // ---- (d) a genuine rejection is still not marked, unchanged from today ---------------------------

    [Fact]
    public async Task AGenuinelyRejectedPosting_IsStillNotMarkedProcessed()
    {
        // Unchanged behaviour, asserted because this task added a branch immediately in front of it. A
        // posting with no fiscal period covering its date is a real refusal: finance has to open the period
        // and re-drive, so marking it would strand the movement out of the ledger permanently.
        _fixture.DbContext.FiscalPeriods.RemoveRange(await _fixture.DbContext.FiscalPeriods.ToListAsync());
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var notification = CostEvent();

        await Bridge().Handle(notification, CancellationToken.None);

        Assert.Empty(await PostedEntriesAsync());
        Assert.False(await MarkedProcessedAsync(notification.Event.EventId));
    }

    // ---- the inputs -----------------------------------------------------------------------------------

    private CreateSystemJournalEntryCommand SystemEntry(Guid sourceId) =>
        new(
            _periodId,
            new DateOnly(2026, 9, 15),
            $"Inventory received: item {_itemId}",
            Lines(),
            SourceType: InventoryPostingSource.SourceType,
            SourceId: sourceId);

    private CreateJournalEntryCommand ManualEntry(string description) =>
        new(_periodId, new DateOnly(2026, 9, 15), description, Lines());

    private List<CreateJournalEntryLineInput> Lines() =>
    [
        new(_assetAccountId, 25m, 0m, "JOD", null),
        new(_grniAccountId, 0m, 25m, "JOD", null),
    ];

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
