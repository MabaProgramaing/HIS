using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// How a location is replenished (spec §23). The distinction is who notices the shortfall: par levels
/// are noticed by a report someone reads, kanban by a card someone physically turns over when a bin
/// runs dry. Wards run on kanban precisely because nobody there is reading stock reports.
/// </summary>
public enum ReplenishmentMethod
{
    ParLevel = 1,
    TwoBinKanban = 2,
}

/// <summary>
/// The stock level a specific item should be kept at in a specific warehouse (spec §23).
///
/// This exists because <see cref="Item.MinQuantity"/> is a single global number, and a hospital does
/// not stock a ward the way it stocks the main store. The same item can sensibly sit at 500 in central
/// stores and 12 on a ward trolley; one figure for both either floods the ward or starves it. Where a
/// par level exists it governs; the item-level minimum remains the fallback for locations nobody has
/// configured.
/// </summary>
public sealed class StockParLevel : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>Optional: par levels can be set per storage location within a large warehouse.</summary>
    public Guid? LocationId { get; private set; }

    public ReplenishmentMethod Method { get; private set; }

    /// <summary>The level at/below which replenishment is due.</summary>
    public decimal ReorderPoint { get; private set; }

    /// <summary>The level replenishment tops up to. Must exceed the reorder point.</summary>
    public decimal ParQuantity { get; private set; }

    /// <summary>
    /// Safety stock held on top of the reorder point, where the location warrants it. Recorded
    /// separately rather than folded into the reorder point so the buffer stays visible and reviewable.
    /// </summary>
    public decimal? SafetyStock { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>When someone last checked whether these numbers still reflect real usage.</summary>
    public DateTimeOffset? LastReviewedAt { get; private set; }

    private StockParLevel()
    {
    }

    public static StockParLevel Create(
        Guid itemId,
        Guid warehouseId,
        decimal reorderPoint,
        decimal parQuantity,
        ReplenishmentMethod method = ReplenishmentMethod.ParLevel,
        Guid? locationId = null,
        decimal? safetyStock = null,
        string? notes = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        Validate(reorderPoint, parQuantity, safetyStock);

        return new StockParLevel
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            Method = method,
            ReorderPoint = reorderPoint,
            ParQuantity = parQuantity,
            SafetyStock = safetyStock,
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void Update(decimal reorderPoint, decimal parQuantity, decimal? safetyStock, string? notes)
    {
        Validate(reorderPoint, parQuantity, safetyStock);

        ReorderPoint = reorderPoint;
        ParQuantity = parQuantity;
        SafetyStock = safetyStock;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Records that someone reviewed these numbers against actual usage.</summary>
    public void MarkReviewed(DateTimeOffset reviewedAt) => LastReviewedAt = reviewedAt;

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    /// <summary>How much to order to bring the location back to par, given what is there now.</summary>
    public decimal SuggestedQuantity(decimal quantityOnHand) => Math.Max(0m, ParQuantity - quantityOnHand);

    public bool IsBreached(decimal quantityOnHand) => quantityOnHand <= ReorderPoint;

    private static void Validate(decimal reorderPoint, decimal parQuantity, decimal? safetyStock)
    {
        if (reorderPoint < 0)
            throw new ArgumentOutOfRangeException(nameof(reorderPoint), "Reorder point cannot be negative.");

        if (parQuantity <= reorderPoint)
        {
            throw new ArgumentOutOfRangeException(
                nameof(parQuantity),
                "The par level must exceed the reorder point, otherwise replenishing never restores the buffer.");
        }

        if (safetyStock is < 0)
            throw new ArgumentOutOfRangeException(nameof(safetyStock), "Safety stock cannot be negative.");
    }
}

public enum KanbanBinState
{
    /// <summary>Being drawn from. Nothing to do.</summary>
    InUse = 1,

    /// <summary>Emptied and flagged for refill — the card has been turned.</summary>
    Empty = 2,

    /// <summary>Refill requested and on its way.</summary>
    Replenishing = 3,
}

/// <summary>
/// One bin in a two-bin kanban loop (spec §23).
///
/// The two-bin system works because it needs no counting and no report: stock is drawn from one bin
/// while the other stands full and untouched. When the first empties, that bin is the signal — it goes
/// for refill and the ward starts on the reserve. The reorder point is not a number someone monitors;
/// it is the physical fact of an empty bin, which is why this works on a ward where nobody is reading
/// stock levels.
///
/// Modelling it as a real entity rather than deriving it from quantities is the point: the signal is a
/// discrete event with an owner and a timestamp, and collapsing it back into "on hand ≤ X" would throw
/// away exactly the property that makes kanban dependable.
/// </summary>
public sealed class KanbanBin : AuditableEntity
{
    public Guid StockParLevelId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    /// <summary>Human-facing label on the physical bin card — what someone reads off the shelf.</summary>
    public string BinCode { get; private set; } = null!;

    /// <summary>How much a full bin holds. The refill quantity, by construction.</summary>
    public decimal BinQuantity { get; private set; }

    public KanbanBinState State { get; private set; }

    public DateTimeOffset? EmptiedAt { get; private set; }

    public Guid? EmptiedByUserId { get; private set; }

    public DateTimeOffset? ReplenishmentRequestedAt { get; private set; }

    /// <summary>The department requisition raised to refill this bin, once one exists.</summary>
    public Guid? ReplenishmentRequisitionId { get; private set; }

    public DateTimeOffset? LastRefilledAt { get; private set; }

    private KanbanBin()
    {
    }

    public static KanbanBin Create(
        Guid stockParLevelId,
        Guid itemId,
        Guid warehouseId,
        string binCode,
        decimal binQuantity,
        Guid? locationId = null)
    {
        if (stockParLevelId == Guid.Empty)
            throw new ArgumentException("Par level is required.", nameof(stockParLevelId));

        if (string.IsNullOrWhiteSpace(binCode))
            throw new ArgumentException("A bin needs a code someone can read off the shelf.", nameof(binCode));

        if (binQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(binQuantity), "Bin quantity must be positive.");

        return new KanbanBin
        {
            StockParLevelId = stockParLevelId,
            ItemId = itemId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            BinCode = binCode.Trim(),
            BinQuantity = binQuantity,
            State = KanbanBinState.InUse,
        };
    }

    /// <summary>
    /// The kanban signal: someone turned the card because the bin ran dry. This is the whole mechanism
    /// — a person, a time, and a bin, rather than a threshold nobody was watching.
    /// </summary>
    public void MarkEmpty(DateTimeOffset emptiedAt, Guid? emptiedByUserId)
    {
        if (State != KanbanBinState.InUse)
            throw new InvalidOperationException($"Cannot empty a bin that is {State}.");

        State = KanbanBinState.Empty;
        EmptiedAt = emptiedAt;
        EmptiedByUserId = emptiedByUserId;

        AddDomainEvent(new KanbanBinEmptiedDomainEvent(
            Id, StockParLevelId, ItemId, WarehouseId, LocationId, BinCode, BinQuantity, emptiedAt));
    }

    /// <summary>Links the requisition raised to refill this bin.</summary>
    public void MarkReplenishing(DateTimeOffset requestedAt, Guid? requisitionId)
    {
        if (State != KanbanBinState.Empty)
            throw new InvalidOperationException($"Cannot request replenishment for a bin that is {State}.");

        State = KanbanBinState.Replenishing;
        ReplenishmentRequestedAt = requestedAt;
        ReplenishmentRequisitionId = requisitionId;
    }

    /// <summary>
    /// The bin came back full and goes to the back of the loop. Clears the signal fields so the next
    /// cycle starts clean — a stale emptied-at would make the bin look overdue forever.
    /// </summary>
    public void MarkRefilled(DateTimeOffset refilledAt)
    {
        if (State == KanbanBinState.InUse)
            throw new InvalidOperationException("That bin was never flagged as empty.");

        State = KanbanBinState.InUse;
        LastRefilledAt = refilledAt;
        EmptiedAt = null;
        EmptiedByUserId = null;
        ReplenishmentRequestedAt = null;
        ReplenishmentRequisitionId = null;
    }
}
