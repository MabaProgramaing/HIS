using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Department requisition lifecycle (spec §14.2 / Appendix A). Distinct from
/// <see cref="PurchaseRequisitionStatus"/>: that one asks procurement to buy, this one asks a
/// supplying store to send stock it already holds, so it runs through picking and custody transfer
/// rather than through sourcing.
/// </summary>
public enum DepartmentRequisitionStatus
{
    Draft = 1,
    Requested = 2,
    PendingExternalApproval = 3,
    Approved = 4,
    Picking = 5,
    Issued = 6,
    InTransit = 7,
    Received = 8,
    Closed = 9,
    Rejected = 10,
    Cancelled = 11,
}

public enum DepartmentRequisitionPriority
{
    Routine = 1,
    Urgent = 2,
    Emergency = 3,
}

/// <summary>
/// A department asking a supplying store for stock it already holds (spec §14.2). The document runs
/// all the way from request to confirmed receipt because custody matters: stock that has left the
/// main store but not yet been confirmed by the ward is neither store's available stock, and this is
/// the record that says so.
///
/// Partial fulfilment is first-class. A line records what was asked for, what was actually issued,
/// and what was explicitly left unfulfilled — the shortfall stays visible as a backorder rather than
/// being silently rounded away when the requisition closes.
/// </summary>
public sealed class DepartmentRequisition : AuditableEntity
{
    public string Number { get; private set; } = null!;

    /// <summary>The department store asking for stock.</summary>
    public Guid RequestingWarehouseId { get; private set; }

    /// <summary>The store being asked to supply it.</summary>
    public Guid SupplyingWarehouseId { get; private set; }

    public DateOnly? NeededByDate { get; private set; }

    public DepartmentRequisitionPriority Priority { get; private set; }

    public DepartmentRequisitionStatus Status { get; private set; } = DepartmentRequisitionStatus.Draft;

    /// <summary>
    /// Opaque references to the clinical context this request serves. Inventory does not own patient
    /// or procedure records and must not depend on their schemas (spec §3.3).
    /// </summary>
    public Guid? PatientReferenceId { get; private set; }

    public Guid? ProcedureReferenceId { get; private set; }

    /// <summary>Cost centre the consumption is charged to (spec §14.2).</summary>
    public string? CostCenterReference { get; private set; }

    /// <summary>Bin/shelf in the requesting store the stock should be put away to.</summary>
    public Guid? DestinationLocationId { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public Guid? IssuedByUserId { get; private set; }

    public DateTimeOffset? IssuedAt { get; private set; }

    /// <summary>Who confirmed the goods actually arrived — deliberately not the issuer (spec §15.3).</summary>
    public Guid? ReceivedByUserId { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Why the requisition was closed with quantity still outstanding, when it was.</summary>
    public string? ClosureExplanation { get; private set; }

    private readonly List<DepartmentRequisitionLine> _lines = [];

    public IReadOnlyCollection<DepartmentRequisitionLine> Lines => _lines.AsReadOnly();

    private DepartmentRequisition()
    {
    }

    public static DepartmentRequisition Create(
        Func<Guid, string> numberFactory,
        Guid requestingWarehouseId,
        Guid supplyingWarehouseId,
        DepartmentRequisitionPriority priority = DepartmentRequisitionPriority.Routine,
        DateOnly? neededByDate = null,
        Guid? patientReferenceId = null,
        Guid? procedureReferenceId = null,
        string? costCenterReference = null,
        Guid? destinationLocationId = null,
        Guid? requestedByUserId = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (requestingWarehouseId == Guid.Empty)
            throw new ArgumentException("Requesting warehouse is required.", nameof(requestingWarehouseId));

        if (supplyingWarehouseId == Guid.Empty)
            throw new ArgumentException("Supplying warehouse is required.", nameof(supplyingWarehouseId));

        if (requestingWarehouseId == supplyingWarehouseId)
            throw new ArgumentException("A store cannot requisition from itself.", nameof(supplyingWarehouseId));

        var requisition = new DepartmentRequisition
        {
            RequestingWarehouseId = requestingWarehouseId,
            SupplyingWarehouseId = supplyingWarehouseId,
            Priority = priority,
            NeededByDate = neededByDate,
            PatientReferenceId = patientReferenceId,
            ProcedureReferenceId = procedureReferenceId,
            CostCenterReference = string.IsNullOrWhiteSpace(costCenterReference) ? null : costCenterReference.Trim(),
            DestinationLocationId = destinationLocationId,
            RequestedByUserId = requestedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = DepartmentRequisitionStatus.Draft,
        };

        var number = numberFactory(requisition.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Requisition number is required.", nameof(numberFactory));

        requisition.Number = number.Trim();

        return requisition;
    }

    public DepartmentRequisitionLine AddLine(
        Guid itemId,
        decimal requestedQuantity,
        string? note = null,
        Guid? requiredManufacturerId = null,
        Guid? doseFormItemId = null,
        Guid? storageConditionItemId = null,
        bool requiresColdChain = false,
        SubstitutionAcceptability substitutionAcceptability = SubstitutionAcceptability.AnyEquivalent,
        SupplyPriority priority = SupplyPriority.Routine)
    {
        if (Status != DepartmentRequisitionStatus.Draft)
            throw new InvalidOperationException($"Cannot add lines to a requisition in {Status} status.");

        if (_lines.Any(l => l.ItemId == itemId))
            throw new InvalidOperationException("That item is already on this requisition; adjust the existing line instead.");

        var line = DepartmentRequisitionLine.Create(itemId, requestedQuantity, note);
        line.ApplyConstraints(
            requiredManufacturerId, doseFormItemId, storageConditionItemId,
            requiresColdChain, substitutionAcceptability, priority);
        _lines.Add(line);

        return line;
    }

    public decimal TotalRequestedQuantity => _lines.Sum(l => l.RequestedQuantity);

    public decimal TotalIssuedQuantity => _lines.Sum(l => l.IssuedQuantity);

    /// <summary>Quantity still owed to the department: not yet issued and not written off.</summary>
    public decimal TotalOutstandingQuantity => _lines.Sum(l => l.OutstandingQuantity);

    public bool HasBackorder => _lines.Any(l => l.OutstandingQuantity > 0);

    /// <summary>Submits the request and raises the event the approval seam listens for (spec §14.2).</summary>
    public void Submit()
    {
        if (Status != DepartmentRequisitionStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a requisition in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A requisition needs at least one line.");

        Status = DepartmentRequisitionStatus.Requested;

        AddDomainEvent(new DepartmentRequisitionSubmittedDomainEvent(
            Id, Number, RequestingWarehouseId, SupplyingWarehouseId, Priority.ToString(), TotalRequestedQuantity));
    }

    /// <summary>Parks the requisition while the shared workflow platform routes it (spec §14.2, §37).</summary>
    public void MarkPendingExternalApproval()
    {
        if (Status != DepartmentRequisitionStatus.Requested)
            throw new InvalidOperationException($"Cannot route a requisition in {Status} status for approval.");

        Status = DepartmentRequisitionStatus.PendingExternalApproval;
    }

    /// <summary>
    /// Records an approval decision. Accepts both Requested (inline approval, no workflow configured)
    /// and PendingExternalApproval (platform outcome), and is idempotent against a replayed outcome —
    /// a second call on an already-decided requisition is ignored rather than throwing, because the
    /// workflow platform may legitimately redeliver.
    /// </summary>
    public void RecordApprovalOutcome(bool approved)
    {
        if (Status is DepartmentRequisitionStatus.Approved or DepartmentRequisitionStatus.Rejected)
            return;

        if (Status is not (DepartmentRequisitionStatus.Requested or DepartmentRequisitionStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot record an approval outcome for a requisition in {Status} status.");

        Status = approved ? DepartmentRequisitionStatus.Approved : DepartmentRequisitionStatus.Rejected;
    }

    /// <summary>Moves to Picking once a pick list has been generated against the approved request.</summary>
    public void StartPicking()
    {
        if (Status != DepartmentRequisitionStatus.Approved)
            throw new InvalidOperationException($"Cannot start picking a requisition in {Status} status.");

        Status = DepartmentRequisitionStatus.Picking;
    }

    /// <summary>
    /// Records what was actually issued against a line. Called once per line as the issue posts;
    /// quantity may be less than requested, and the shortfall stays visible as a backorder.
    /// </summary>
    public void RecordIssue(Guid lineId, decimal quantity)
    {
        if (Status is not (DepartmentRequisitionStatus.Picking or DepartmentRequisitionStatus.Approved))
            throw new InvalidOperationException($"Cannot issue against a requisition in {Status} status.");

        Line(lineId).RecordIssue(quantity);
    }

    /// <summary>
    /// Closes out the issue step: stock has left the supplying store and is in the department's
    /// custody but not yet confirmed. Raises <see cref="StockIssuedToDepartmentDomainEvent"/>.
    /// </summary>
    public void MarkIssued(Guid issuedByUserId, DateTimeOffset issuedAt)
    {
        if (Status is not (DepartmentRequisitionStatus.Picking or DepartmentRequisitionStatus.Approved))
            throw new InvalidOperationException($"Cannot mark a requisition in {Status} status as issued.");

        if (TotalIssuedQuantity <= 0)
            throw new InvalidOperationException("Nothing has been issued against this requisition.");

        IssuedByUserId = issuedByUserId;
        IssuedAt = issuedAt;
        Status = DepartmentRequisitionStatus.InTransit;

        AddDomainEvent(new StockIssuedToDepartmentDomainEvent(
            Id, Number, SupplyingWarehouseId, RequestingWarehouseId, TotalIssuedQuantity, HasBackorder));
    }

    /// <summary>
    /// The receiving department confirms custody (spec §15.3). A different person from the issuer:
    /// a transfer confirmed by the same hands that sent it proves nothing about whether it arrived.
    /// </summary>
    public void ConfirmReceipt(Guid receivedByUserId, DateTimeOffset receivedAt)
    {
        if (Status != DepartmentRequisitionStatus.InTransit)
            throw new InvalidOperationException($"Cannot confirm receipt of a requisition in {Status} status.");

        ReceivedByUserId = receivedByUserId;
        ReceivedAt = receivedAt;
        Status = DepartmentRequisitionStatus.Received;
    }

    /// <summary>
    /// Records quantity the supplying store will not send at all, closing the gap explicitly rather
    /// than leaving a backorder open forever (spec §14.2).
    /// </summary>
    public void RecordUnfulfilled(Guid lineId, decimal quantity, string reason)
    {
        if (Status is DepartmentRequisitionStatus.Closed or DepartmentRequisitionStatus.Cancelled)
            throw new InvalidOperationException($"Cannot change a requisition in {Status} status.");

        Line(lineId).RecordUnfulfilled(quantity, reason);
    }

    /// <summary>
    /// Closes the requisition. One with quantity still outstanding can only be closed with an
    /// explanation — silently closing a shortfall would lose the fact that the department never got
    /// what it asked for.
    /// </summary>
    public void Close(string? explanation)
    {
        if (Status is not (DepartmentRequisitionStatus.Received or DepartmentRequisitionStatus.InTransit))
            throw new InvalidOperationException($"Cannot close a requisition in {Status} status.");

        if (TotalOutstandingQuantity > 0 && string.IsNullOrWhiteSpace(explanation))
        {
            throw new InvalidOperationException(
                "This requisition still has outstanding quantity; closing it requires an explanation.");
        }

        ClosureExplanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        Status = DepartmentRequisitionStatus.Closed;
    }

    public void Cancel()
    {
        if (Status is not (DepartmentRequisitionStatus.Draft or DepartmentRequisitionStatus.Requested
            or DepartmentRequisitionStatus.PendingExternalApproval or DepartmentRequisitionStatus.Approved))
        {
            throw new InvalidOperationException($"Cannot cancel a requisition in {Status} status.");
        }

        Status = DepartmentRequisitionStatus.Cancelled;
    }

    private DepartmentRequisitionLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException("That line is not on this requisition.");
}

/// <summary>One requested item (spec §14.2).</summary>
public sealed class DepartmentRequisitionLine : AuditableEntity
{
    public Guid DepartmentRequisitionId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal RequestedQuantity { get; private set; }

    public decimal IssuedQuantity { get; private set; }

    /// <summary>Quantity the supplying store explicitly declined to send, with a reason.</summary>
    public decimal UnfulfilledQuantity { get; private set; }

    public string? UnfulfilledReason { get; private set; }

    public string? Note { get; private set; }

    /// <summary>
    /// The clinical constraints the requesting department attaches to this line (spec §11; HIS-076).
    /// Structured, so the picker can filter and the store can be held to them: pharmacy sends the
    /// product's approved manufacturer, its dose form and storage condition, whether it needs cold
    /// chain, how far substitution may go, and how hard the line presses. All optional -- a line from
    /// a department with nothing to say about them carries the defaults.
    /// </summary>
    public Guid? RequiredManufacturerId { get; private set; }

    public Guid? DoseFormItemId { get; private set; }

    public Guid? StorageConditionItemId { get; private set; }

    public bool RequiresColdChain { get; private set; }

    public SubstitutionAcceptability SubstitutionAcceptability { get; private set; } = SubstitutionAcceptability.AnyEquivalent;

    public SupplyPriority Priority { get; private set; } = SupplyPriority.Routine;

    private DepartmentRequisitionLine()
    {
    }

    internal static DepartmentRequisitionLine Create(Guid itemId, decimal requestedQuantity, string? note)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (requestedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedQuantity), "Requested quantity must be positive.");

        return new DepartmentRequisitionLine
        {
            ItemId = itemId,
            RequestedQuantity = requestedQuantity,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    /// <summary>What the department is still owed: requested, less issued, less what was written off.</summary>
    public decimal OutstandingQuantity => RequestedQuantity - IssuedQuantity - UnfulfilledQuantity;

    /// <summary>
    /// Attaches the requesting department's clinical constraints (spec §11; HIS-076). Set at creation
    /// from master data, not edited afterwards: a line already being picked against one set of rules
    /// must not change them underneath the picker.
    /// </summary>
    internal void ApplyConstraints(
        Guid? requiredManufacturerId,
        Guid? doseFormItemId,
        Guid? storageConditionItemId,
        bool requiresColdChain,
        SubstitutionAcceptability substitutionAcceptability,
        SupplyPriority priority)
    {
        RequiredManufacturerId = requiredManufacturerId;
        DoseFormItemId = doseFormItemId;
        StorageConditionItemId = storageConditionItemId;
        RequiresColdChain = requiresColdChain;
        SubstitutionAcceptability = substitutionAcceptability;
        Priority = priority;
    }

    internal void RecordIssue(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Issued quantity must be positive.");

        if (quantity > OutstandingQuantity)
        {
            throw new InvalidOperationException(
                $"Cannot issue {quantity}; only {OutstandingQuantity} is still outstanding on this line.");
        }

        IssuedQuantity += quantity;
    }

    internal void RecordUnfulfilled(decimal quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Unfulfilled quantity must be positive.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Writing off outstanding quantity requires a reason.", nameof(reason));

        if (quantity > OutstandingQuantity)
        {
            throw new InvalidOperationException(
                $"Cannot write off {quantity}; only {OutstandingQuantity} is still outstanding on this line.");
        }

        UnfulfilledQuantity += quantity;
        UnfulfilledReason = reason.Trim();
    }
}
