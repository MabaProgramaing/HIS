using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public enum PickListStatus
{
    Open = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4,
}

public enum PickLineStatus
{
    Pending = 1,
    Picked = 2,
    PartiallyPicked = 3,
    Unavailable = 4,
}

/// <summary>
/// The physical work of getting stock off the shelf for an approved requisition (spec §17).
/// Generated on approval, one line per requested item, each carrying a suggested lot the system
/// believes should go out first (FEFO, refined in P59).
///
/// The suggestion is advice, not instruction: the picker records the lot actually taken, and that is
/// what the ledger posts. A system that assumed its own suggestion was followed would produce a
/// traceability record that quietly disagrees with the physical stock on the ward (spec §17.2).
/// </summary>
public sealed class PickList : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid DepartmentRequisitionId { get; private set; }

    public Guid SupplyingWarehouseId { get; private set; }

    public PickListStatus Status { get; private set; } = PickListStatus.Open;

    public Guid? AssignedPickerUserId { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<PickLine> _lines = [];

    public IReadOnlyCollection<PickLine> Lines => _lines.AsReadOnly();

    private PickList()
    {
    }

    public static PickList Create(
        Func<Guid, string> numberFactory,
        Guid departmentRequisitionId,
        Guid supplyingWarehouseId,
        Guid? assignedPickerUserId = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (departmentRequisitionId == Guid.Empty)
            throw new ArgumentException("Requisition is required.", nameof(departmentRequisitionId));

        if (supplyingWarehouseId == Guid.Empty)
            throw new ArgumentException("Supplying warehouse is required.", nameof(supplyingWarehouseId));

        var pickList = new PickList
        {
            DepartmentRequisitionId = departmentRequisitionId,
            SupplyingWarehouseId = supplyingWarehouseId,
            AssignedPickerUserId = assignedPickerUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = PickListStatus.Open,
        };

        var number = numberFactory(pickList.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Pick list number is required.", nameof(numberFactory));

        pickList.Number = number.Trim();

        return pickList;
    }

    public PickLine AddLine(
        Guid departmentRequisitionLineId,
        Guid itemId,
        decimal requestedQuantity,
        Guid? suggestedStockLotId = null,
        string? suggestedLotNumber = null,
        DateOnly? suggestedExpiryDate = null,
        Guid? suggestedLocationId = null)
    {
        if (Status is PickListStatus.Completed or PickListStatus.Cancelled)
            throw new InvalidOperationException($"Cannot add lines to a pick list in {Status} status.");

        var line = PickLine.Create(
            departmentRequisitionLineId, itemId, requestedQuantity,
            suggestedStockLotId, suggestedLotNumber, suggestedExpiryDate, suggestedLocationId);

        _lines.Add(line);

        return line;
    }

    public decimal TotalPickedQuantity => _lines.Sum(l => l.PickedQuantity);

    public bool AllLinesResolved => _lines.All(l => l.Status != PickLineStatus.Pending);

    /// <summary>Records what the picker actually took for one line, and advances the list's own status.</summary>
    public void ConfirmPick(
        Guid lineId,
        decimal pickedQuantity,
        Guid? pickedStockLotId,
        string? pickedLotNumber,
        DateOnly? pickedExpiryDate,
        Guid? pickedLocationId,
        string? overrideReason)
    {
        if (Status is PickListStatus.Completed or PickListStatus.Cancelled)
            throw new InvalidOperationException($"Cannot pick against a list in {Status} status.");

        var line = Line(lineId);
        line.ConfirmPick(pickedQuantity, pickedStockLotId, pickedLotNumber, pickedExpiryDate, pickedLocationId, overrideReason);

        Status = PickListStatus.InProgress;
    }

    /// <summary>Marks a line as unpickable — the shelf was empty, or the stock was not usable.</summary>
    public void MarkLineUnavailable(Guid lineId, string reason)
    {
        if (Status is PickListStatus.Completed or PickListStatus.Cancelled)
            throw new InvalidOperationException($"Cannot change a pick list in {Status} status.");

        Line(lineId).MarkUnavailable(reason);
        Status = PickListStatus.InProgress;
    }

    /// <summary>
    /// Closes the pick. Every line must have been resolved one way or another — picked, partially
    /// picked, or explicitly unavailable — so an untouched line cannot be mistaken for a zero pick.
    /// </summary>
    public void Complete(DateTimeOffset completedAt)
    {
        if (Status is PickListStatus.Completed or PickListStatus.Cancelled)
            throw new InvalidOperationException($"Cannot complete a pick list in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A pick list needs at least one line.");

        if (!AllLinesResolved)
            throw new InvalidOperationException("Every line must be picked or marked unavailable before completing the pick.");

        Status = PickListStatus.Completed;
        CompletedAt = completedAt;
    }

    public void Cancel()
    {
        if (Status == PickListStatus.Completed)
            throw new InvalidOperationException("A completed pick list cannot be cancelled.");

        Status = PickListStatus.Cancelled;
    }

    private PickLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException("That line is not on this pick list.");
}

/// <summary>
/// One line of picking work (spec §17.2). Carries both what the system suggested and what the picker
/// actually took, deliberately as separate fields: the difference between them is the audit trail
/// that shows when FEFO was overridden and why.
/// </summary>
public sealed class PickLine : AuditableEntity
{
    public Guid PickListId { get; private set; }

    public Guid DepartmentRequisitionLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal RequestedQuantity { get; private set; }

    public decimal PickedQuantity { get; private set; }

    public Guid? SuggestedStockLotId { get; private set; }

    public string? SuggestedLotNumber { get; private set; }

    public DateOnly? SuggestedExpiryDate { get; private set; }

    public Guid? SuggestedLocationId { get; private set; }

    public Guid? PickedStockLotId { get; private set; }

    public string? PickedLotNumber { get; private set; }

    public DateOnly? PickedExpiryDate { get; private set; }

    public Guid? PickedLocationId { get; private set; }

    /// <summary>Why the picker took a different lot from the one suggested (spec §17.1).</summary>
    public string? OverrideReason { get; private set; }

    public string? UnavailableReason { get; private set; }

    public PickLineStatus Status { get; private set; } = PickLineStatus.Pending;

    private PickLine()
    {
    }

    internal static PickLine Create(
        Guid departmentRequisitionLineId,
        Guid itemId,
        decimal requestedQuantity,
        Guid? suggestedStockLotId,
        string? suggestedLotNumber,
        DateOnly? suggestedExpiryDate,
        Guid? suggestedLocationId)
    {
        if (departmentRequisitionLineId == Guid.Empty)
            throw new ArgumentException("Requisition line is required.", nameof(departmentRequisitionLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (requestedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedQuantity), "Requested quantity must be positive.");

        return new PickLine
        {
            DepartmentRequisitionLineId = departmentRequisitionLineId,
            ItemId = itemId,
            RequestedQuantity = requestedQuantity,
            SuggestedStockLotId = suggestedStockLotId,
            SuggestedLotNumber = string.IsNullOrWhiteSpace(suggestedLotNumber) ? null : suggestedLotNumber.Trim(),
            SuggestedExpiryDate = suggestedExpiryDate,
            SuggestedLocationId = suggestedLocationId,
            Status = PickLineStatus.Pending,
        };
    }

    /// <summary>True when the picker took a different lot from the one the system proposed.</summary>
    public bool IsLotOverride =>
        SuggestedStockLotId is not null && PickedStockLotId is not null && SuggestedStockLotId != PickedStockLotId;

    internal void ConfirmPick(
        decimal pickedQuantity,
        Guid? pickedStockLotId,
        string? pickedLotNumber,
        DateOnly? pickedExpiryDate,
        Guid? pickedLocationId,
        string? overrideReason)
    {
        if (pickedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(pickedQuantity), "Picked quantity must be positive.");

        if (pickedQuantity > RequestedQuantity)
            throw new InvalidOperationException($"Cannot pick {pickedQuantity}; only {RequestedQuantity} was requested.");

        PickedQuantity = pickedQuantity;
        PickedStockLotId = pickedStockLotId;
        PickedLotNumber = string.IsNullOrWhiteSpace(pickedLotNumber) ? null : pickedLotNumber.Trim();
        PickedExpiryDate = pickedExpiryDate;
        PickedLocationId = pickedLocationId;
        OverrideReason = string.IsNullOrWhiteSpace(overrideReason) ? null : overrideReason.Trim();
        UnavailableReason = null;

        Status = pickedQuantity < RequestedQuantity ? PickLineStatus.PartiallyPicked : PickLineStatus.Picked;
    }

    internal void MarkUnavailable(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Marking a line unavailable requires a reason.", nameof(reason));

        PickedQuantity = 0m;
        UnavailableReason = reason.Trim();
        Status = PickLineStatus.Unavailable;
    }
}
