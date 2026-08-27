using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

public enum InventoryAdjustmentStatus
{
    Draft = 1,
    Proposed = 2,
    PendingExternalApproval = 3,
    Authorized = 4,
    Posted = 5,
    Rejected = 6,
    Cancelled = 7,
}

/// <summary>
/// A controlled ledger correction (spec §24). NO business logic ever edits a stock balance
/// directly (spec §24.2) — an adjustment carries every mandated field (reason code, actor, before/
/// after quantity + status, difference, value impact, source reference) and only becomes real when
/// <c>PostInventoryAdjustment</c> appends the corresponding InventoryTransaction rows after
/// authorization. Large variances route through the shared workflow platform for approval; small
/// ones can be authorized inline by a user with the <c>inventory:adjustments:authorize</c>
/// permission.
/// </summary>
public sealed class InventoryAdjustment : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid WarehouseId { get; private set; }

    public InventoryAdjustmentStatus Status { get; private set; }

    /// <summary>The cycle/stock count whose variance produced this adjustment, when applicable (spec §23.2).</summary>
    public Guid? SourceCountId { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    private readonly List<InventoryAdjustmentLine> _lines = [];

    public IReadOnlyCollection<InventoryAdjustmentLine> Lines => _lines.AsReadOnly();

    private InventoryAdjustment()
    {
    }

    public static InventoryAdjustment Create(Func<Guid, string> numberFactory, Guid warehouseId, Guid? sourceCountId, string? note)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var adjustment = new InventoryAdjustment
        {
            WarehouseId = warehouseId,
            Status = InventoryAdjustmentStatus.Draft,
            SourceCountId = sourceCountId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };

        var number = numberFactory(adjustment.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Adjustment number is required.", nameof(numberFactory));
        adjustment.Number = number.Trim();

        return adjustment;
    }

    public void AddLine(
        Guid itemId, Guid? locationId, Guid? stockLotId, StockStatus stockStatus,
        decimal beforeQuantity, decimal afterQuantity, string reasonCode, decimal? valueImpact, string? note)
    {
        if (Status != InventoryAdjustmentStatus.Draft)
            throw new InvalidOperationException("Lines can only be edited while the adjustment is in Draft status.");

        _lines.Add(InventoryAdjustmentLine.Create(
            itemId, locationId, stockLotId, stockStatus, beforeQuantity, afterQuantity, reasonCode, valueImpact, note));
    }

    public void RemoveLine(Guid lineId)
    {
        if (Status != InventoryAdjustmentStatus.Draft)
            throw new InvalidOperationException("Lines can only be edited while the adjustment is in Draft status.");

        _lines.RemoveAll(l => l.Id == lineId);
    }

    /// <summary>Total absolute quantity difference across all lines — drives the approval-threshold routing fact.</summary>
    public decimal TotalAbsoluteDifference => _lines.Sum(l => Math.Abs(l.DifferenceQuantity));

    public decimal TotalValueImpact => _lines.Sum(l => l.ValueImpact ?? 0m);

    public void Propose()
    {
        if (Status != InventoryAdjustmentStatus.Draft)
            throw new InvalidOperationException($"Cannot propose an adjustment in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot propose an adjustment with no lines.");

        Status = InventoryAdjustmentStatus.Proposed;
        AddDomainEvent(new InventoryAdjustmentProposedDomainEvent(
            Id, Number, WarehouseId, TotalAbsoluteDifference, TotalValueImpact));
    }

    /// <summary>Marks that the adjustment is now waiting on the external workflow platform's decision.</summary>
    public void MarkPendingExternalApproval()
    {
        if (Status != InventoryAdjustmentStatus.Proposed)
            throw new InvalidOperationException($"Cannot send an adjustment in {Status} status for approval.");

        Status = InventoryAdjustmentStatus.PendingExternalApproval;
    }

    /// <summary>Authorizes the adjustment (inline by a privileged user, or on a positive workflow outcome).</summary>
    public void Authorize()
    {
        if (Status is not (InventoryAdjustmentStatus.Proposed or InventoryAdjustmentStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot authorize an adjustment in {Status} status.");

        Status = InventoryAdjustmentStatus.Authorized;
    }

    public void Reject(string? reason)
    {
        if (Status is not (InventoryAdjustmentStatus.Proposed or InventoryAdjustmentStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot reject an adjustment in {Status} status.");

        Status = InventoryAdjustmentStatus.Rejected;
        Note = string.IsNullOrWhiteSpace(reason) ? Note : $"{Note} | Rejected: {reason.Trim()}";
    }

    public void MarkPosted(DateTimeOffset postedAt)
    {
        if (Status != InventoryAdjustmentStatus.Authorized)
            throw new InvalidOperationException($"Cannot post an adjustment in {Status} status.");

        Status = InventoryAdjustmentStatus.Posted;
        PostedAt = postedAt;
        AddDomainEvent(new InventoryAdjustedDomainEvent(Id, Number, WarehouseId, _lines.Count, TotalValueImpact));
    }

    public void Cancel()
    {
        if (Status is InventoryAdjustmentStatus.Posted or InventoryAdjustmentStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel an adjustment in {Status} status.");

        Status = InventoryAdjustmentStatus.Cancelled;
    }
}
