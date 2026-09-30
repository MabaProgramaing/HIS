using System.Globalization;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostSystemJournalEntry;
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
/// posting. It now sends <see cref="PostSystemJournalEntryCommand"/>, which carries no permission because
/// no person initiates it; the finance endpoint keeps its own. That command also <b>posts</b> the entry: a
/// Draft here would be absent from every report, which counts Posted entries only.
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
    /// <summary>The inbox source this handler records its processed events under.</summary>
    public const string InboxSource = "inventory";

    private const string Source = InboxSource;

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
            // make. Mark it processed so a replay does not keep revisiting it.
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
            // base currency is configured, and JournalEntryBuilder refuses that state
            // twice over (JournalEntry.InvalidCurrency if USD is not in the chart, JournalEntry.NoBaseCurrency
            // for the condition itself). Refusing here instead, with the same named reason its six sibling
            // handlers use, because "finance has not set up the chart of currencies yet" is a configuration
            // gap to report, not a currency to invent.
            logger.LogInformation(
                "No base currency is configured yet; inventory event {EventId} was not journalled.",
                message.EventId);

            return;
        }

        var description = $"Inventory {Describe(movement)}: item {movement.ItemId}";

        // PostSystemJournalEntryCommand, not CreateJournalEntryCommand, and this is the whole of HIS-182.
        // The in-process publisher re-raises the event inside the triggering request's scope, so the command
        // sent from here runs AS WHOEVER MOVED THE STOCK -- and the permission-gated one demands
        // "billing:journal-entries:write", which no seeded role holds. A storekeeper's costed movement was
        // refused at the ledger door and recorded as a rejected posting. The re-drive could not recover it
        // either: the dispatcher is a BackgroundService with no HttpContext, so authorization refused every
        // retry as unauthenticated, forever.
        //
        // No drafter is recorded on purpose: nobody drafted this entry, and JournalEntry's own doc
        // comment says null is the right answer for a system-derived one. Recording the storekeeper as the
        // maker would be worse than recording nobody, because maker-checker would then be comparing an
        // approver against a person who never made a decision.
        var result = await sender.Send(
            new PostSystemJournalEntryCommand(
                period.Id,
                entryDate,
                description,
                InventoryPostingSource.SourceType,
                message.EventId,
                [
                    new CreateJournalEntryLineInput(
                        accounts.Value.DebitAccountId, amount, 0m, currencyCode, description),
                    new CreateJournalEntryLineInput(
                        accounts.Value.CreditAccountId, 0m, amount, currencyCode, description),
                ]),
            cancellationToken);

        // Already posted, so this is a re-drive of an event whose entry committed and whose inbox row did
        // not (HIS-223). The two saves are separate by necessity -- see MarkDoneAsync below -- so a crash,
        // kill or cancellation between them is a state the system has to be able to leave, and the only way
        // out is to recognise the posting that is already there and finish the marking.
        //
        // This MUST come before the failure path below. That path deliberately does not mark, so a genuine
        // rejection stays re-drivable; a duplicate taking it would be re-driven forever, refused forever,
        // and never marked.
        if (result.IsFailure && result.FirstError.Code == JournalEntryBuilder.DuplicateSourceReferenceErrorCode)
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
    /// depends on why the value moved, which direction alone cannot say -- an outbound movement may
    /// be consumption, a write-off, a count loss, a receipt being taken back, or merely one leg of an
    /// internal transfer that changes nothing in the ledger.
    ///
    /// A movement with no transaction type (an event raised before it was carried) is treated as the
    /// plain case for its direction, exactly as before.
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
                if (movement.ReasonCode is InventoryReasonCodes.GoodsReceiptVoid or InventoryReasonCodes.SupplierReturn)
                {
                    // Stock going back out undoes the accrual its receipt created: the liability to
                    // the supplier falls with it. It is not consumption, and never an expense.
                    var grni = await AccountForAsync(
                        InventoryPostingPurpose.GoodsReceivedNotInvoiced, facilityId, cancellationToken);

                    return grni is null ? null : (grni.Value, asset.Value);
                }

                if (movement.TransactionType is InventoryTransactionType.TransferOut
                    or InventoryTransactionType.TransferInTransitOut)
                {
                    // Value that is only changing warehouse. Its receiving leg posts nothing, so
                    // posting this one would strand an expense with no matching asset coming back.
                    return null;
                }

                if (movement.ReasonCode == InventoryReasonCodes.SalesDelivery)
                {
                    // Goods sold to a customer: Dr Cost of Goods Sold / Cr Inventory (spec §26).
                    var costOfSales = await CostOfSalesAccountAsync(facilityId, cancellationToken);

                    return costOfSales is null ? null : (costOfSales.Value, asset.Value);
                }

                var purpose = movement.TransactionType switch
                {
                    InventoryTransactionType.DisposalOut => InventoryPostingPurpose.WriteOffExpense,
                    InventoryTransactionType.NegativeAdjustment => InventoryPostingPurpose.AdjustmentVariance,
                    _ => InventoryPostingPurpose.ConsumptionExpense,
                };

                var expense = await AccountForAsync(purpose, facilityId, cancellationToken);

                return expense is null ? null : (expense.Value, asset.Value);
            }

            case InventoryCostDirection.Absorbed:
            {
                // Goods a customer sent back (or a voided delivery) come back at the cost they shipped at,
                // taking that cost back out of the cost of sales the delivery charged it to.
                if (movement.ReasonCode is InventoryReasonCodes.SalesReturn or InventoryReasonCodes.SalesDeliveryVoid)
                {
                    var costOfSales = await CostOfSalesAccountAsync(facilityId, cancellationToken);

                    return costOfSales is null ? null : (asset.Value, costOfSales.Value);
                }

                // Mostly the receiving leg of an internal move, where the general ledger has nothing
                // to say. A count gain is the exception: stock appeared that the books did not have.
                if (movement.TransactionType != InventoryTransactionType.PositiveAdjustment)
                    return null;

                var variance = await AccountForAsync(
                    InventoryPostingPurpose.AdjustmentVariance, facilityId, cancellationToken);

                return variance is null ? null : (asset.Value, variance.Value);
            }

            default:
                return null;
        }
    }

    /// <summary>What the movement was, in words a ledger reader can use -- "issued" alone would
    /// describe a receipt void or a write-off just as well as consumption.</summary>
    private static string Describe(Movement movement) => movement.Direction switch
    {
        InventoryCostDirection.Received => "received",
        InventoryCostDirection.Issued when movement.ReasonCode == InventoryReasonCodes.GoodsReceiptVoid => "receipt reversed",
        InventoryCostDirection.Issued when movement.ReasonCode == InventoryReasonCodes.SupplierReturn => "returned to supplier",
        InventoryCostDirection.Issued when movement.TransactionType == InventoryTransactionType.DisposalOut => "written off",
        InventoryCostDirection.Issued when movement.TransactionType == InventoryTransactionType.NegativeAdjustment => "count loss",
        InventoryCostDirection.Issued when movement.ReasonCode == InventoryReasonCodes.SalesDelivery => "sold",
        InventoryCostDirection.Issued => "issued",
        InventoryCostDirection.Absorbed when movement.TransactionType == InventoryTransactionType.PositiveAdjustment => "count gain",
        InventoryCostDirection.Absorbed when movement.ReasonCode == InventoryReasonCodes.SalesReturn => "returned by customer",
        InventoryCostDirection.Absorbed when movement.ReasonCode == InventoryReasonCodes.SalesDeliveryVoid => "delivery voided",
        _ => movement.Direction.ToString().ToLowerInvariant(),
    };

    /// <summary>The Cost of Goods Sold account where one is mapped, otherwise Consumption Expense -- so a chart with no
    /// COGS mapping keeps booking deliveries exactly as it did before the purpose existed.</summary>
    private async Task<Guid?> CostOfSalesAccountAsync(Guid? facilityId, CancellationToken cancellationToken) =>
        await AccountForAsync(InventoryPostingPurpose.CostOfGoodsSold, facilityId, cancellationToken)
        ?? await AccountForAsync(InventoryPostingPurpose.ConsumptionExpense, facilityId, cancellationToken);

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

    /// <summary>
    /// Whether the event says enough to be booked correctly. Anything that is not a receipt needs its
    /// transaction type, because direction alone cannot tell consumption from a write-off, a count loss,
    /// a receipt being taken back or an internal transfer -- and booking the wrong one is worse than
    /// booking nothing. Events raised before the type was carried cannot be classified.
    /// </summary>
    public static bool CarriesEnoughToClassify(IntegrationEvent message) =>
        TryReadMovement(message, out var movement)
        && (movement.Direction == InventoryCostDirection.Received || movement.TransactionType is not null);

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
        message.Payload.TryGetValue("reasonCode", out var reasonCode);

        InventoryTransactionType? transactionType =
            message.Payload.TryGetValue("transactionType", out var typeText)
            && Enum.TryParse<InventoryTransactionType>(typeText, out var parsedType)
                ? parsedType
                : null;

        movement = new Movement(
            message.AggregateId,
            Guid.TryParse(warehouseText, out var warehouseId) ? warehouseId : Guid.Empty,
            quantity,
            unitCost,
            string.IsNullOrWhiteSpace(currency) ? null : currency,
            direction,
            transactionType,
            string.IsNullOrWhiteSpace(reasonCode) ? null : reasonCode);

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
        InventoryCostDirection Direction,
        InventoryTransactionType? TransactionType,
        string? ReasonCode);
}
