using System.Globalization;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.InventoryPosting;

/// <summary>
/// Posts inventory value movements into the general ledger.
///
/// Until this existed, inventory was journalled only in its own ledger. The outbox published
/// <c>Inventory.Cost.Posted.v1</c> on every costed movement, <c>OutboxDispatcher</c> re-published it
/// as an <see cref="IntegrationEventNotification"/>, and nothing anywhere subscribed: messages were
/// written, marked Published, and read only by a diagnostics screen. No inventory movement reached
/// finance at all.
///
/// <b>Why this event rather than the business ones.</b> The finance-facing events inventory
/// advertises — stock disposed, consignment consumed — mostly carry quantity without money, so they
/// cannot fund a posting on their own. <c>Inventory.Cost.Posted.v1</c> is raised by
/// <c>ItemCostState</c> on every movement that changes stock value and always carries both quantity
/// and unit cost, which makes it the one complete seam. It gained a direction for exactly this
/// purpose: quantity is always positive, so without it a receipt and an issue are indistinguishable.
///
/// <b>Idempotency.</b> The outbox is at-least-once by design, so a redelivery must not post a second
/// journal entry. <see cref="IInboxGuard"/> is checked before any work and recorded after, keyed on
/// the envelope EventId.
///
/// <b>When it deliberately does nothing.</b> If finance has not mapped the accounts, or the movement
/// falls in no open fiscal period, this logs and returns rather than throwing. A stock movement must
/// never fail because bookkeeping is unconfigured — the inventory ledger is the source of truth, and
/// finance catching up afterwards is a reconciliation, not a lost transaction.
///
/// <para>
/// <b>That last sentence was true about the intent and false about the mechanism, until HIS-156.</b>
/// Returning normally is a successful handle, so the dispatcher marks the outbox row
/// <c>Published</c> — and it selects only <c>Pending</c> or <c>Failed</c>. <b>The movement never came
/// back, so there was nothing for finance to catch up with.</b> The same was true of the rejected-posting
/// branch below, whose comment promised it would "come back on the next dispatcher sweep"; it would not.
/// </para>
///
/// <para>
/// <b>And until HIS-182 it reached finance only for an administrator.</b> This handler sent the
/// permission-gated <c>CreateJournalEntryCommand</c>, and the in-process publisher runs it inside the
/// triggering request's scope — so the posting was authorized as the person who moved the stock. <b>No
/// seeded role holds any <c>billing:</c> permission</b>, so every costed movement raised by a storekeeper,
/// a receiving inspector or an inventory controller was refused at the ledger door and logged as a rejected
/// posting. It now sends <c>CreateSystemJournalEntryCommand</c>, which carries no permission because no
/// person initiates it; the finance endpoint keeps its own.
/// </para>
///
/// <para>
/// <b>What fixes it is not a new record but a reference.</b> Each successful posting now stamps
/// <c>SourceType</c>/<c>SourceId</c> — columns <c>JournalEntry</c> already had and nothing passed — so
/// the set of un-journalled movements is <b>derived</b> by
/// <c>ListUnpostedInventoryMovementsQuery</c> rather than recorded a second time. See that query for why
/// the derived shape was chosen over a pending-posting row.
/// </para>
/// </summary>
public sealed class InventoryCostToJournalHandler(
    IApplicationDbContext dbContext,
    ISender sender,
    IInboxGuard inboxGuard,
    ILogger<InventoryCostToJournalHandler> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    private const string Source = "inventory";

    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var message = notification.Event;

        if (message.EventType != InventoryEventTypes.InventoryCostPosted)
            return;

        var messageId = message.EventId.ToString();

        if (await inboxGuard.AlreadyProcessedAsync(messageId, Source, cancellationToken))
            return;

        if (!TryReadMovement(message, out var movement))
        {
            logger.LogWarning(
                "Inventory cost event {EventId} could not be read as a movement; nothing was journalled.",
                message.EventId);

            return;
        }

        var accounts = await ResolveAccountsAsync(movement, message.FacilityId, cancellationToken);

        if (accounts is null)
        {
            logger.LogInformation(
                "No posting accounts resolved for a {Direction} movement in facility {FacilityId}; "
                + "inventory event {EventId} was not journalled.",
                movement.Direction, message.FacilityId, message.EventId);

            return;
        }

        var entryDate = DateOnly.FromDateTime(message.OccurredAt.UtcDateTime);

        var period = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.StartDate <= entryDate && p.EndDate >= entryDate && p.Status == FiscalPeriodStatus.Open,
                cancellationToken);

        if (period is null)
        {
            logger.LogInformation(
                "No open fiscal period covers {EntryDate}; inventory event {EventId} was not journalled.",
                entryDate, message.EventId);

            return;
        }

        var amount = Math.Round(movement.Quantity * movement.UnitCost, 4);

        if (amount <= 0)
        {
            // A zero-valued movement is real — stock with no recorded cost — but there is no entry to
            // make. Mark it processed so it does not come round again on every dispatcher sweep.
            await MarkDoneAsync(messageId, message.EventType, cancellationToken);
            return;
        }

        // Many purchase orders never have a currency set explicitly (it is optional deal terms, not
        // required to receive against them), so the movement's own currency is frequently blank. Fall
        // back to whichever currency finance has marked as the base one rather than a hardcoded code
        // that may not even exist in this deployment's chart of currencies.
        var currencyCode = movement.CurrencyCode ?? await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency)
            .Select(c => c.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (currencyCode is null)
        {
            // HIS-182: this line used to end "?? \"USD\"", which is exactly the hardcoded code the comment
            // above rejects. It was dead as well as self-contradictory -- the fallback fires only when no
            // base currency is configured, and CreateSystemJournalEntryCommandHandler refuses that state
            // twice over (JournalEntry.InvalidCurrency if USD is not in the chart, JournalEntry.NoBaseCurrency
            // for the condition itself). Refusing here instead, with the same named reason its six sibling
            // handlers use, because "finance has not set up the chart of currencies yet" is a configuration
            // gap to report, not a currency to invent.
            logger.LogInformation(
                "No base currency is configured yet; inventory event {EventId} was not journalled.",
                message.EventId);

            return;
        }

        var description = $"Inventory {movement.Direction.ToString().ToLowerInvariant()}: item {movement.ItemId}";

        // CreateSystemJournalEntryCommand, not CreateJournalEntryCommand, and this is the whole of HIS-182.
        // The in-process publisher re-raises the event inside the triggering request's scope, so the command
        // sent from here runs AS WHOEVER MOVED THE STOCK -- and the permission-gated one demands
        // "billing:journal-entries:write", which no seeded role holds. A storekeeper's costed movement was
        // refused at the ledger door and recorded as a rejected posting. The re-drive could not recover it
        // either: the dispatcher is a BackgroundService with no HttpContext, so authorization refused every
        // retry as unauthenticated, forever.
        //
        // CreatedByUserId is left null on purpose: nobody drafted this entry, and JournalEntry's own doc
        // comment says null is the right answer for a system-derived one. Recording the storekeeper as the
        // maker would be worse than recording nobody, because maker-checker would then be comparing an
        // approver against a person who never made a decision.
        var result = await sender.Send(
            new CreateSystemJournalEntryCommand(
                period.Id,
                entryDate,
                description,
                [
                    new CreateJournalEntryLineInput(
                        accounts.Value.DebitAccountId, amount, 0m, currencyCode, description),
                    new CreateJournalEntryLineInput(
                        accounts.Value.CreditAccountId, 0m, amount, currencyCode, description),
                ],
                SourceType: InventoryPostingSource.SourceType,
                SourceId: message.EventId),
            cancellationToken);

        // Already posted, so this is a re-drive of an event whose entry committed and whose inbox row did
        // not (HIS-223). The two saves are separate by necessity -- see MarkDoneAsync below -- so a crash,
        // kill or cancellation between them is a state the system has to be able to leave, and the only way
        // out is to recognise the posting that is already there and finish the marking.
        //
        // This MUST come before the failure path below. That path deliberately does not mark, so a genuine
        // rejection stays re-drivable; a duplicate taking it would be re-driven forever, refused forever,
        // and never marked.
        if (result.IsFailure && result.FirstError.Code == CreateSystemJournalEntryCommandHandler.DuplicateSourceReferenceErrorCode)
        {
            logger.LogInformation(
                "Inventory event {EventId} was already journalled; marking it processed rather than posting again.",
                message.EventId);

            await MarkDoneAsync(messageId, message.EventType, cancellationToken);
            return;
        }

        if (result.IsFailure)
        {
            logger.LogWarning(
                "Journal entry for inventory event {EventId} was rejected: {Error}",
                message.EventId, result.FirstError.Message);

            // Deliberately not marked processed, so a re-drive can run it again. Note this does NOT
            // come back by itself: the outbox row is already Published and the dispatcher selects only
            // Pending or Failed (HIS-156). It is visible through ListUnpostedInventoryMovementsQuery and
            // is re-driven explicitly.
            return;
        }

        await MarkDoneAsync(messageId, message.EventType, cancellationToken);
    }

    /// <summary>
    /// MarkProcessedAsync only adds the inbox row; without a save it is never persisted and the guard
    /// silently stops guarding. The journal entry commits in its own transaction via the pipeline, so
    /// this save is separate by necessity.
    /// </summary>
    private async Task MarkDoneAsync(string messageId, string eventType, CancellationToken cancellationToken)
    {
        await inboxGuard.MarkProcessedAsync(messageId, Source, eventType, cancellationToken: cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Which two accounts the movement touches. Stock on hand is always one side; what sits opposite
    /// depends on why the value moved.
    /// </summary>
    private async Task<(Guid DebitAccountId, Guid CreditAccountId)?> ResolveAccountsAsync(
        Movement movement, Guid? facilityId, CancellationToken cancellationToken)
    {
        var asset = await AccountForAsync(InventoryPostingPurpose.InventoryAsset, facilityId, cancellationToken);

        if (asset is null)
            return null;

        switch (movement.Direction)
        {
            case InventoryCostDirection.Received:
            {
                // A purchase: stock rises and the payable is accrued until the invoice arrives.
                var grni = await AccountForAsync(
                    InventoryPostingPurpose.GoodsReceivedNotInvoiced, facilityId, cancellationToken);

                return grni is null ? null : (asset.Value, grni.Value);
            }

            case InventoryCostDirection.Issued:
            {
                var expense = await AccountForAsync(
                    InventoryPostingPurpose.ConsumptionExpense, facilityId, cancellationToken);

                return expense is null ? null : (expense.Value, asset.Value);
            }

            case InventoryCostDirection.Absorbed:
                // The receiving leg of an internal move. Value already in stock is only changing
                // location, so the general ledger has nothing to say about it.
                return null;

            default:
                return null;
        }
    }

    /// <summary>A facility mapping wins over the central fallback, which is the row with no facility.</summary>
    private async Task<Guid?> AccountForAsync(
        InventoryPostingPurpose purpose, Guid? facilityId, CancellationToken cancellationToken)
    {
        var candidates = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
            .Where(m => m.Purpose == purpose && m.IsActive && (m.FacilityId == facilityId || m.FacilityId == null))
            .Select(m => new { m.FacilityId, m.AccountId })
            .ToListAsync(cancellationToken);

        var own = candidates.FirstOrDefault(m => m.FacilityId == facilityId);

        if (own is not null)
            return own.AccountId;

        return candidates.FirstOrDefault(m => m.FacilityId == null)?.AccountId;
    }

    private static bool TryReadMovement(IntegrationEvent message, out Movement movement)
    {
        movement = default;

        if (!message.Payload.TryGetValue("direction", out var directionText)
            || !Enum.TryParse<InventoryCostDirection>(directionText, out var direction))
        {
            return false;
        }

        if (!TryReadDecimal(message, "quantity", out var quantity)
            || !TryReadDecimal(message, "unitCost", out var unitCost))
        {
            return false;
        }

        message.Payload.TryGetValue("warehouseId", out var warehouseText);
        message.Payload.TryGetValue("currencyCode", out var currency);

        movement = new Movement(
            message.AggregateId,
            Guid.TryParse(warehouseText, out var warehouseId) ? warehouseId : Guid.Empty,
            quantity,
            unitCost,
            string.IsNullOrWhiteSpace(currency) ? null : currency,
            direction);

        return true;
    }

    private static bool TryReadDecimal(IntegrationEvent message, string key, out decimal value)
    {
        value = 0m;

        return message.Payload.TryGetValue(key, out var text)
            && decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }

    private readonly record struct Movement(
        Guid ItemId,
        Guid WarehouseId,
        decimal Quantity,
        decimal UnitCost,
        string? CurrencyCode,
        InventoryCostDirection Direction);
}
