using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.InventoryPosting;

/// <summary>Identifies a journal entry as having been produced by the inventory posting handler.</summary>
public static class InventoryPostingSource
{
    public const string SourceType = "inventory";
}

/// <summary>
/// Reads the movement facts out of an <c>Inventory.Cost.Posted.v1</c> payload. Deliberately a second,
/// read-only parse rather than a refactor of <c>InventoryCostToJournalHandler.TryReadMovement</c>: this
/// query must answer for envelopes the handler could NOT read, which is one of the reasons a movement
/// goes un-journalled, and a shared parser that threw or returned false would hide exactly that case.
/// </summary>
internal sealed record InventoryMovementPayload(decimal Quantity, decimal UnitCost, InventoryCostDirection Direction)
{
    internal static InventoryMovementPayload? TryRead(string json)
    {
        Dictionary<string, string>? payload;

        try
        {
            payload = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }

        if (payload is null
            || !payload.TryGetValue("direction", out var directionText)
            || !Enum.TryParse<InventoryCostDirection>(directionText, out var direction)
            || !TryReadDecimal(payload, "quantity", out var quantity)
            || !TryReadDecimal(payload, "unitCost", out var unitCost))
        {
            return null;
        }

        return new InventoryMovementPayload(quantity, unitCost, direction);
    }

    private static bool TryReadDecimal(IReadOnlyDictionary<string, string> payload, string key, out decimal value)
    {
        value = 0m;

        return payload.TryGetValue(key, out var text)
            && decimal.TryParse(
                text, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out value);
    }
}

/// <summary>Why a costed stock movement has no journal entry. Recomputed at read time, never stored.</summary>
public enum UnpostedInventoryReason
{
    /// <summary>The payload could not be read as a movement — a bad or out-of-date envelope.</summary>
    Unreadable = 1,

    /// <summary>Finance has not mapped the accounts this movement's direction needs.</summary>
    AccountsNotMapped = 2,

    /// <summary>No open fiscal period covers the movement's date.</summary>
    NoOpenFiscalPeriod = 3,

    /// <summary>Stock with no recorded cost. Real, but there is no entry to make — not a defect.</summary>
    ZeroValue = 4,

    /// <summary>Nothing is blocking it any more; it was skipped earlier and can be re-driven now.</summary>
    ReadyToPost = 5,
}

public sealed record UnpostedInventoryMovementDto(
    Guid EventId,
    Guid ItemId,
    Guid? FacilityId,
    DateTimeOffset OccurredAt,
    string Direction,
    decimal Quantity,
    decimal UnitCost,
    decimal Amount,
    UnpostedInventoryReason Reason);

/// <summary>
/// Every costed stock movement that reached the posting handler and produced no journal entry
/// (HIS-156) — <b>derived, never recorded</b>.
///
/// <para>
/// <b>Which of the two shapes this is, and why.</b> The task offered a pending-posting row written at
/// the moment of the skip, or a query that derives the set from movements with no journal line. This is
/// the second, for three reasons:
/// </para>
///
/// <para>
/// <b>1. It cannot drift.</b> A stored row is a second copy of an answer, and a second copy is a thing
/// that can disagree — post an entry by hand and the row stays, clear the row and the movement
/// disappears. The derivation is the answer.
/// </para>
///
/// <para>
/// <b>2. The reason is recomputed, which is strictly more useful than the reason recorded.</b> A row
/// written at the moment of the skip preserves why it failed <em>then</em>. What finance needs is why it
/// is blocked <em>now</em>: once the missing account is mapped, this query stops saying
/// <see cref="UnpostedInventoryReason.AccountsNotMapped"/> and starts saying
/// <see cref="UnpostedInventoryReason.ReadyToPost"/>, which is the difference between a list of
/// complaints and a work queue.
/// </para>
///
/// <para>
/// <b>3. It costs no migration.</b> The outbox row is already a durable, queryable record of the
/// movement, and <c>JournalEntry.SourceType</c>/<c>SourceId</c> already existed. A new table would have
/// added roughly 52,000 lines to a migrations folder that has just crossed its squash threshold
/// (HIS-155) — a real cost, paid to store something already derivable.
/// </para>
///
/// <para>
/// The honest trade-off the task named: this is more expensive to read than a stored row. It is a
/// NOT EXISTS against journal entries over the inventory-cost events, which at this scale is
/// unremarkable, and it is a finance review screen rather than a hot path.
/// </para>
/// </summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.")]
public sealed record ListUnpostedInventoryMovementsQuery(Guid? FacilityId = null, int Take = 200)
    : IQuery<Result<IReadOnlyList<UnpostedInventoryMovementDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}

/// <summary>The same set as a single number, for a dashboard tile or a health signal.</summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.")]
public sealed record CountUnpostedInventoryMovementsQuery(Guid? FacilityId = null)
    : IQuery<Result<int>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}

/// <summary>
/// Puts one skipped movement back in front of the dispatcher (HIS-156).
///
/// <para>
/// <b>Re-driving is setting the outbox row back to Pending, and nothing more.</b> The handler already
/// refuses to post twice — <c>IInboxGuard</c> is keyed on the same event id — and the three skip
/// branches deliberately never wrote an inbox row, so a movement that was skipped will run again while
/// one that was posted will not. That is why this needs no bespoke replay path: the existing dispatcher
/// and the existing guard already do the work correctly.
/// </para>
/// </summary>
public sealed record RedriveInventoryPostingCommand(Guid EventId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}

public sealed class ListUnpostedInventoryMovementsQueryHandler(
    IApplicationDbContext dbContext, UnpostedInventoryMovementReader reader)
    : IRequestHandler<ListUnpostedInventoryMovementsQuery, Result<IReadOnlyList<UnpostedInventoryMovementDto>>>
{
    public async Task<Result<IReadOnlyList<UnpostedInventoryMovementDto>>> Handle(
        ListUnpostedInventoryMovementsQuery request, CancellationToken cancellationToken)
    {
        var rows = await reader.UnpostedAsync(request.FacilityId, request.Take, cancellationToken);

        return Result.Success<IReadOnlyList<UnpostedInventoryMovementDto>>(rows);
    }
}

public sealed class CountUnpostedInventoryMovementsQueryHandler(UnpostedInventoryMovementReader reader)
    : IRequestHandler<CountUnpostedInventoryMovementsQuery, Result<int>>
{
    public async Task<Result<int>> Handle(
        CountUnpostedInventoryMovementsQuery request, CancellationToken cancellationToken)
    {
        // Counted through the same reader rather than a separate COUNT query, so the number and the list
        // can never disagree about what "unposted" means.
        var rows = await reader.UnpostedAsync(request.FacilityId, int.MaxValue, cancellationToken);

        return Result.Success(rows.Count);
    }
}

public sealed class RedriveInventoryPostingCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<RedriveInventoryPostingCommand, Result>
{
    public async Task<Result> Handle(RedriveInventoryPostingCommand request, CancellationToken cancellationToken)
    {
        var message = await dbContext.OutboxMessages
            .FirstOrDefaultAsync(m => m.EventId == request.EventId, cancellationToken);

        if (message is null)
            return Result.Failure(Error.NotFound("InventoryPosting.MovementNotFound", "No such inventory movement."));

        if (message.EventType != InventoryEventTypes.InventoryCostPosted)
        {
            return Result.Failure(Error.Validation(
                "InventoryPosting.NotAnInventoryMovement",
                "That message is not an inventory cost movement."));
        }

        var alreadyPosted = await dbContext.JournalEntries.AsNoTracking().AnyAsync(
            e => e.SourceType == InventoryPostingSource.SourceType && e.SourceId == request.EventId,
            cancellationToken);

        if (alreadyPosted)
        {
            return Result.Failure(Error.Conflict(
                "InventoryPosting.AlreadyPosted",
                "That movement already has a journal entry."));
        }

        message.MarkForRedelivery();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// The derivation itself, shared by the list, the count and the tests so there is exactly one answer to
/// "which movements were not journalled".
/// </summary>
public sealed class UnpostedInventoryMovementReader(IApplicationDbContext dbContext)
{
    public async Task<IReadOnlyList<UnpostedInventoryMovementDto>> UnpostedAsync(
        Guid? facilityId, int take, CancellationToken cancellationToken)
    {
        var postedSourceIds = dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.SourceType == InventoryPostingSource.SourceType && e.SourceId != null)
            .Select(e => e.SourceId!.Value);

        var candidates = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType == InventoryEventTypes.InventoryCostPosted)
            .Where(m => facilityId == null || m.FacilityId == facilityId)
            .Where(m => !postedSourceIds.Contains(m.EventId))
            .OrderBy(m => m.Id)
            .Take(take == int.MaxValue ? int.MaxValue : take)
            .Select(m => new
            {
                m.EventId,
                m.AggregateId,
                m.FacilityId,
                m.OccurredAt,
                m.Payload,
            })
            .ToListAsync(cancellationToken);

        // The reason is worked out here, in memory, against the CURRENT configuration -- that is the
        // whole point of deriving rather than recording. A movement blocked last week by an unmapped
        // account reports ReadyToPost the moment the account is mapped.
        var openPeriods = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.Status == FiscalPeriodStatus.Open)
            .Select(p => new OpenPeriod(p.StartDate, p.EndDate))
            .ToListAsync(cancellationToken);

        var maps = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
            .Where(m => m.IsActive)
            .Select(m => new AccountMapping(m.Purpose, m.FacilityId))
            .ToListAsync(cancellationToken);

        var results = new List<UnpostedInventoryMovementDto>(candidates.Count);

        foreach (var candidate in candidates)
        {
            var payload = InventoryMovementPayload.TryRead(candidate.Payload);

            if (payload is null)
            {
                results.Add(new UnpostedInventoryMovementDto(
                    candidate.EventId, candidate.AggregateId, candidate.FacilityId, candidate.OccurredAt,
                    "Unknown", 0m, 0m, 0m, UnpostedInventoryReason.Unreadable));

                continue;
            }

            var amount = Math.Round(payload.Quantity * payload.UnitCost, 4);
            var entryDate = DateOnly.FromDateTime(candidate.OccurredAt.UtcDateTime);

            var reason = Reason(payload, amount, entryDate, candidate.FacilityId, openPeriods, maps);

            results.Add(new UnpostedInventoryMovementDto(
                candidate.EventId, candidate.AggregateId, candidate.FacilityId, candidate.OccurredAt,
                payload.Direction.ToString(), payload.Quantity, payload.UnitCost, amount, reason));
        }

        return results;
    }

    private sealed record OpenPeriod(DateOnly StartDate, DateOnly EndDate);

    private sealed record AccountMapping(InventoryPostingPurpose Purpose, Guid? FacilityId);

    private static UnpostedInventoryReason Reason(
        InventoryMovementPayload payload,
        decimal amount,
        DateOnly entryDate,
        Guid? facilityId,
        IReadOnlyList<OpenPeriod> openPeriods,
        IReadOnlyList<AccountMapping> maps)
    {
        if (amount <= 0)
            return UnpostedInventoryReason.ZeroValue;

        var purposes = RequiredPurposes(payload.Direction);

        // An Absorbed movement needs no accounts, so it is not a gap -- reported as ZeroValue, the
        // "real, but there is nothing to post" bucket, rather than as a missing mapping.
        if (purposes.Count == 0)
            return UnpostedInventoryReason.ZeroValue;

        var mapped = purposes.All(purpose =>
            maps.Any(m => m.Purpose == purpose && (m.FacilityId == facilityId || m.FacilityId == null)));

        if (!mapped)
            return UnpostedInventoryReason.AccountsNotMapped;

        var covered = openPeriods.Any(p => p.StartDate <= entryDate && p.EndDate >= entryDate);

        return covered ? UnpostedInventoryReason.ReadyToPost : UnpostedInventoryReason.NoOpenFiscalPeriod;
    }

    /// <summary>
    /// Mirrors <c>InventoryCostToJournalHandler.ResolveAccountsAsync</c>. An <c>Absorbed</c> movement is
    /// the receiving leg of an internal move and has nothing to say to the general ledger, so it needs
    /// no accounts and is not a gap.
    /// </summary>
    private static IReadOnlyList<InventoryPostingPurpose> RequiredPurposes(InventoryCostDirection direction) =>
        direction switch
        {
            InventoryCostDirection.Received =>
                [InventoryPostingPurpose.InventoryAsset, InventoryPostingPurpose.GoodsReceivedNotInvoiced],
            InventoryCostDirection.Issued =>
                [InventoryPostingPurpose.InventoryAsset, InventoryPostingPurpose.ConsumptionExpense],
            _ => [],
        };
}
