using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing;

/// <summary>
/// A stock movement that could not be journalled is visible and re-drivable (HIS-156).
///
/// <para>
/// <b>What was wrong, and it was one sentence rather than a bug.</b>
/// <c>InventoryCostToJournalHandler</c> skips posting when the accounts are unmapped, when no open
/// fiscal period covers the movement, or when the amount is zero — justified, correctly, by <i>"a stock
/// movement must never fail because bookkeeping is unconfigured … finance catching up afterwards is a
/// reconciliation, not a lost transaction."</i> The intent is right. The mechanism was not: returning
/// normally is a <b>successful</b> handle, so the dispatcher marks the outbox row <c>Published</c>, and
/// it selects only <c>Pending</c> or <c>Failed</c>. <b>The movement never came back, so there was
/// nothing to reconcile from.</b>
/// </para>
///
/// <para>
/// <b>The set is derived, not recorded.</b> Each posting now stamps <c>SourceType</c>/<c>SourceId</c>,
/// so "was this movement journalled?" is answered by looking, and the reason is recomputed against the
/// <em>current</em> configuration rather than preserved from the moment of the skip.
/// </para>
/// </summary>
public class InventoryCostJournalGapTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly DateTimeOffset _occurred = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    private UnpostedInventoryMovementReader Reader() => new(_fixture.DbContext);

    // ---- One test per reason the handler skips -----------------------------------------------------

    [Fact]
    public async Task AMovementSkippedBecauseNoAccountsAreMapped_IsListedWithThatReason()
    {
        await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        await OpenAPeriodCoveringAsync(_occurred);
        // Deliberately no account maps.

        var row = Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None));

        Assert.Equal(UnpostedInventoryReason.AccountsNotMapped, row.Reason);
        Assert.Equal(40m, row.Amount);
    }

    [Fact]
    public async Task AMovementSkippedBecauseNoPeriodIsOpen_IsListedWithThatReason()
    {
        await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        await MapAccountsForIssueAsync();
        // Deliberately no open fiscal period.

        var row = Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None));

        Assert.Equal(UnpostedInventoryReason.NoOpenFiscalPeriod, row.Reason);
    }

    [Fact]
    public async Task AZeroValuedMovement_IsListedAsZeroValueRatherThanAsAFault()
    {
        // Real stock with no recorded cost. There is no entry to make, so this is reported honestly
        // rather than sitting in the queue looking like a configuration problem.
        await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 0m);
        await MapAccountsForIssueAsync();
        await OpenAPeriodCoveringAsync(_occurred);

        var row = Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None));

        Assert.Equal(UnpostedInventoryReason.ZeroValue, row.Reason);
    }

    [Fact]
    public async Task AMovementWhosePayloadCannotBeRead_IsListedRatherThanSilentlyDropped()
    {
        var message = OutboxMessage.Create(
            Guid.CreateVersion7(), InventoryEventTypes.InventoryCostPosted, 1, "ItemCostState",
            Guid.CreateVersion7(), Guid.CreateVersion7(), "{\"direction\":\"Sideways\"}", _occurred);

        _fixture.DbContext.OutboxMessages.Add(message);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None));

        Assert.Equal(UnpostedInventoryReason.Unreadable, row.Reason);
    }

    // ---- The reason is recomputed, which is the point of deriving ----------------------------------

    [Fact]
    public async Task OnceTheMissingAccountIsMapped_TheSameMovementReportsReadyToPost()
    {
        // THE argument for the derived shape. A row written at the moment of the skip would still say
        // "accounts not mapped" after finance mapped them; this becomes a work queue instead of a list
        // of historical complaints.
        await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        await OpenAPeriodCoveringAsync(_occurred);

        Assert.Equal(
            UnpostedInventoryReason.AccountsNotMapped,
            Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None)).Reason);

        await MapAccountsForIssueAsync();

        Assert.Equal(
            UnpostedInventoryReason.ReadyToPost,
            Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None)).Reason);
    }

    // ---- A journalled movement leaves the list ------------------------------------------------------

    [Fact]
    public async Task AMovementThatWasJournalled_IsNotListed()
    {
        var message = await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        await MapAccountsForIssueAsync();
        var period = await OpenAPeriodCoveringAsync(_occurred);

        // The posting stamps its source; that stamp is the whole mechanism.
        var entry = JournalEntry.Create(
            _ => "JE-1", period.Id, DateOnly.FromDateTime(_occurred.UtcDateTime), "Inventory issue",
            InventoryPostingSource.SourceType, message.EventId);

        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await Reader().UnpostedAsync(null, 100, CancellationToken.None));
    }

    [Fact]
    public async Task AJournalEntryFromSomewhereElse_DoesNotHideAMovement()
    {
        // The source stamp has to match on BOTH parts. A hand-written entry that happens to carry the
        // same id in a different source must not mark the movement as done.
        var message = await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        var period = await OpenAPeriodCoveringAsync(_occurred);

        var entry = JournalEntry.Create(
            _ => "JE-1", period.Id, DateOnly.FromDateTime(_occurred.UtcDateTime), "Something else",
            "manual", message.EventId);

        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Single(await Reader().UnpostedAsync(null, 100, CancellationToken.None));
    }

    // ---- Re-driving ---------------------------------------------------------------------------------

    [Fact]
    public async Task RedrivingAMovement_PutsItBackInFrontOfTheDispatcher()
    {
        var message = await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);

        var result = await new RedriveInventoryPostingCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new RedriveInventoryPostingCommand(message.EventId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var row = await _fixture.DbContext.OutboxMessages.AsNoTracking().SingleAsync();
        Assert.Equal(OutboxMessageStatus.Pending, row.Status);
        Assert.Equal(0, row.AttemptCount);
        Assert.Null(row.NextAttemptAt);
    }

    [Fact]
    public async Task RedrivingAMovementThatIsAlreadyJournalled_IsRefused()
    {
        var message = await StageMovementAsync(InventoryCostDirection.Issued, quantity: 4m, unitCost: 10m);
        var period = await OpenAPeriodCoveringAsync(_occurred);

        _fixture.DbContext.JournalEntries.Add(JournalEntry.Create(
            _ => "JE-1", period.Id, DateOnly.FromDateTime(_occurred.UtcDateTime), "Inventory issue",
            InventoryPostingSource.SourceType, message.EventId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new RedriveInventoryPostingCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new RedriveInventoryPostingCommand(message.EventId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryPosting.AlreadyPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task RedrivingSomethingThatIsNotAnInventoryMovement_IsRefused()
    {
        var other = OutboxMessage.Create(
            Guid.CreateVersion7(), "Workflow.Task.Assigned.v1", 1, "Task", Guid.CreateVersion7(),
            Guid.CreateVersion7(), "{}", _occurred);

        _fixture.DbContext.OutboxMessages.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new RedriveInventoryPostingCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new RedriveInventoryPostingCommand(other.EventId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryPosting.NotAnInventoryMovement", result.FirstError.Code);
    }

    // ---- Harness -----------------------------------------------------------------------------------

    private async Task<OutboxMessage> StageMovementAsync(
        InventoryCostDirection direction, decimal quantity, decimal unitCost)
    {
        var payload =
            $"{{\"direction\":\"{direction}\",\"quantity\":\"{quantity}\",\"unitCost\":\"{unitCost}\"}}";

        var message = OutboxMessage.Create(
            Guid.CreateVersion7(), InventoryEventTypes.InventoryCostPosted, 1, "ItemCostState",
            Guid.CreateVersion7(), Guid.CreateVersion7(), payload, _occurred);

        _fixture.DbContext.OutboxMessages.Add(message);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return message;
    }

    private async Task<FiscalPeriod> OpenAPeriodCoveringAsync(DateTimeOffset occurred)
    {
        var date = DateOnly.FromDateTime(occurred.UtcDateTime);
        var year = FiscalYear.Create(
            $"FY{date.Year}", $"Fiscal Year {date.Year}",
            new DateOnly(date.Year, 1, 1), new DateOnly(date.Year, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);
        await _fixture.DbContext.SaveChangesAsync();

        // FiscalPeriod.Create already starts Open -- no Open() call, which would throw.
        var period = FiscalPeriod.Create(
            year.Id, $"{date.Year}-{date.Month:D2}",
            new DateOnly(date.Year, date.Month, 1),
            new DateOnly(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month)));

        _fixture.DbContext.FiscalPeriods.Add(period);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return period;
    }

    private async Task MapAccountsForIssueAsync()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var expense = Account.Create("5100", "Consumption", AccountType.Expense, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(asset, expense);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, asset.Id),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, expense.Id));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();
}
