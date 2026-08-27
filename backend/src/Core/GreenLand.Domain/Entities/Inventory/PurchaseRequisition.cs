using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Requisition lifecycle (spec §6.1 / Appendix A).</summary>
public enum PurchaseRequisitionStatus
{
    Draft = 1,
    Submitted = 2,
    PendingExternalApproval = 3,
    Approved = 4,
    Rejected = 5,
    Returned = 6,
    Sourcing = 7,
    Closed = 8,
    Cancelled = 9,
}

/// <summary>Requestor-set priority of the whole requisition (spec §6.1).</summary>
public enum PurchaseRequisitionPriority
{
    Routine = 1,
    Urgent = 2,
    Emergency = 3,
}

/// <summary>
/// A department's request to procure items (spec §6.1). It is purely a demand document — it never
/// moves stock. On submit it emits <see cref="PurchaseRequisitionSubmittedDomainEvent"/> so the
/// shared workflow platform can route it for approval; the outcome is recorded idempotently through
/// <c>RecordApprovalOutcome</c>. An approved requisition becomes the source for an RFQ or a purchase
/// order (P52 / P53). Replenishment (P66) can create one as a Draft "suggested" requisition.
/// </summary>
public sealed class PurchaseRequisition : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid FacilityId { get; private set; }

    /// <summary>The requesting department's warehouse/store (spec §6.1).</summary>
    public Guid DepartmentWarehouseId { get; private set; }

    public Guid RequestorId { get; private set; }

    public string? BusinessPurpose { get; private set; }

    public PurchaseRequisitionPriority Priority { get; private set; }

    public PurchaseRequisitionStatus Status { get; private set; }

    /// <summary>Whether any line carries a controlled/high-risk item — an approval routing fact (spec §6.2).</summary>
    public bool HasControlledItem { get; private set; }

    public string? ApprovalNote { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    private readonly List<PurchaseRequisitionLine> _lines = [];

    public IReadOnlyCollection<PurchaseRequisitionLine> Lines => _lines.AsReadOnly();

    private PurchaseRequisition()
    {
    }

    public static PurchaseRequisition Create(
        Func<Guid, string> numberFactory, Guid facilityId, Guid departmentWarehouseId, Guid requestorId,
        string? businessPurpose, PurchaseRequisitionPriority priority)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (departmentWarehouseId == Guid.Empty)
            throw new ArgumentException("Department warehouse is required.", nameof(departmentWarehouseId));

        if (requestorId == Guid.Empty)
            throw new ArgumentException("Requestor is required.", nameof(requestorId));

        var requisition = new PurchaseRequisition
        {
            FacilityId = facilityId,
            DepartmentWarehouseId = departmentWarehouseId,
            RequestorId = requestorId,
            BusinessPurpose = string.IsNullOrWhiteSpace(businessPurpose) ? null : businessPurpose.Trim(),
            Priority = priority,
            Status = PurchaseRequisitionStatus.Draft,
        };

        var number = numberFactory(requisition.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Requisition number is required.", nameof(numberFactory));
        requisition.Number = number.Trim();

        return requisition;
    }

    public void UpdateDraft(Guid departmentWarehouseId, string? businessPurpose, PurchaseRequisitionPriority priority)
    {
        EnsureDraft();
        if (departmentWarehouseId == Guid.Empty)
            throw new ArgumentException("Department warehouse is required.", nameof(departmentWarehouseId));

        DepartmentWarehouseId = departmentWarehouseId;
        BusinessPurpose = string.IsNullOrWhiteSpace(businessPurpose) ? null : businessPurpose.Trim();
        Priority = priority;
    }

    public PurchaseRequisitionLine AddLine(
        Guid itemId, decimal quantity, Guid requestedUomId, decimal? estimatedUnitCost, DateOnly? requiredByDate,
        string? justification, PurchaseRequisitionLineUrgency urgency, string? specNotes, Guid? preferredSupplierId,
        string? costCenterRef, string? budgetRef, bool itemIsControlled)
    {
        EnsureDraft();
        var line = PurchaseRequisitionLine.Create(
            itemId, quantity, requestedUomId, estimatedUnitCost, requiredByDate, justification, urgency,
            specNotes, preferredSupplierId, costCenterRef, budgetRef);
        _lines.Add(line);
        if (itemIsControlled)
            HasControlledItem = true;
        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureDraft();
        _lines.RemoveAll(l => l.Id == lineId);
    }

    public void CancelLine(Guid lineId)
    {
        if (Status is PurchaseRequisitionStatus.Closed or PurchaseRequisitionStatus.Cancelled)
            throw new InvalidOperationException($"Cannot change lines on a {Status} requisition.");
        Line(lineId).Cancel();
    }

    public void ReduceLine(Guid lineId, decimal newQuantity)
    {
        if (Status is PurchaseRequisitionStatus.Closed or PurchaseRequisitionStatus.Cancelled)
            throw new InvalidOperationException($"Cannot change lines on a {Status} requisition.");
        Line(lineId).Reduce(newQuantity);
    }

    /// <summary>Splits an open line into the given child quantities; the original is marked <see cref="PurchaseRequisitionLineStatus.Split"/>.</summary>
    public IReadOnlyList<PurchaseRequisitionLine> SplitLine(Guid lineId, IReadOnlyList<decimal> childQuantities)
    {
        if (Status is PurchaseRequisitionStatus.Closed or PurchaseRequisitionStatus.Cancelled)
            throw new InvalidOperationException($"Cannot change lines on a {Status} requisition.");

        var parent = Line(lineId);
        if (childQuantities is null || childQuantities.Count < 2)
            throw new ArgumentException("A split needs at least two child quantities.", nameof(childQuantities));
        if (childQuantities.Any(q => q <= 0))
            throw new ArgumentException("Every split quantity must be positive.", nameof(childQuantities));
        if (childQuantities.Sum() != parent.Quantity)
            throw new ArgumentException("Split quantities must sum to the original line quantity.", nameof(childQuantities));

        parent.MarkSplit();
        var children = childQuantities
            .Select(q => PurchaseRequisitionLine.Create(
                parent.ItemId, q, parent.RequestedUomId, parent.EstimatedUnitCost, parent.RequiredByDate,
                parent.Justification, parent.Urgency, parent.SpecNotes, parent.PreferredSupplierId,
                parent.CostCenterRef, parent.BudgetRef, parent.Id))
            .ToList();
        _lines.AddRange(children);
        return children;
    }

    public decimal EstimatedTotal => _lines
        .Where(l => l.LineStatus is PurchaseRequisitionLineStatus.Open or PurchaseRequisitionLineStatus.Reduced)
        .Sum(l => l.EstimatedLineTotal);

    public void Submit()
    {
        EnsureDraft();
        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot submit a requisition with no lines.");
        if (_lines.All(l => l.LineStatus == PurchaseRequisitionLineStatus.Cancelled))
            throw new InvalidOperationException("Cannot submit a requisition whose lines are all cancelled.");

        Status = PurchaseRequisitionStatus.Submitted;
        SubmittedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new PurchaseRequisitionSubmittedDomainEvent(
            Id, Number, FacilityId, DepartmentWarehouseId, EstimatedTotal, HasControlledItem, Priority.ToString()));
    }

    /// <summary>Marks that the requisition is now waiting on the shared workflow platform's decision.</summary>
    public void MarkPendingExternalApproval()
    {
        if (Status != PurchaseRequisitionStatus.Submitted)
            throw new InvalidOperationException($"Cannot send a {Status} requisition for approval.");

        Status = PurchaseRequisitionStatus.PendingExternalApproval;
    }

    public void Approve(string? note)
    {
        if (Status is not (PurchaseRequisitionStatus.Submitted or PurchaseRequisitionStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot approve a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Approved;
        DecidedAt = DateTimeOffset.UtcNow;
        ApprovalNote = string.IsNullOrWhiteSpace(note) ? ApprovalNote : note.Trim();
    }

    public void Reject(string? reason)
    {
        if (Status is not (PurchaseRequisitionStatus.Submitted or PurchaseRequisitionStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot reject a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Rejected;
        DecidedAt = DateTimeOffset.UtcNow;
        ApprovalNote = string.IsNullOrWhiteSpace(reason) ? ApprovalNote : reason.Trim();
    }

    /// <summary>Sends an approved requisition back to the requestor for revision (spec §6.1).</summary>
    public void ReturnForRevision(string? reason)
    {
        if (Status is not (PurchaseRequisitionStatus.Submitted or PurchaseRequisitionStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot return a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Returned;
        DecidedAt = DateTimeOffset.UtcNow;
        ApprovalNote = string.IsNullOrWhiteSpace(reason) ? ApprovalNote : reason.Trim();
    }

    /// <summary>Marks that sourcing (RFQ / PO) has begun against this approved requisition (spec §6.1).</summary>
    public void MarkSourcing()
    {
        if (Status != PurchaseRequisitionStatus.Approved)
            throw new InvalidOperationException($"Cannot start sourcing on a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Sourcing;
    }

    public void Close()
    {
        if (Status is not (PurchaseRequisitionStatus.Approved or PurchaseRequisitionStatus.Sourcing))
            throw new InvalidOperationException($"Cannot close a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Closed;
    }

    public void Cancel()
    {
        if (Status is PurchaseRequisitionStatus.Closed or PurchaseRequisitionStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a {Status} requisition.");

        Status = PurchaseRequisitionStatus.Cancelled;
    }

    private PurchaseRequisitionLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException($"Line '{lineId}' is not on this requisition.");

    private void EnsureDraft()
    {
        if (Status != PurchaseRequisitionStatus.Draft)
            throw new InvalidOperationException($"The requisition is {Status}; only a draft can be edited.");
    }
}
