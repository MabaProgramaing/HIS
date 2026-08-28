using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Full inter-warehouse transfer lifecycle (spec §15 / Appendix A). Distinct from
/// <see cref="WarehouseTransferStatus"/>, which stays as the one-step "quick transfer" for
/// same-site moves where stock never meaningfully leaves anyone's custody. This is the multi-step
/// path: stock that is dispatched but not yet received belongs to neither store.
/// </summary>
public enum StockTransferStatus
{
    Draft = 1,
    Requested = 2,
    PendingExternalApproval = 3,
    Approved = 4,
    Picked = 5,
    Dispatched = 6,
    InTransit = 7,
    Received = 8,
    Closed = 9,
    Rejected = 10,
    Cancelled = 11,
}

/// <summary>How a receiving discrepancy on a transfer was settled (spec §15.3).</summary>
public enum TransferDiscrepancyResolution
{
    Pending = 1,
    AcceptedShortage = 2,
    FoundInTransit = 3,
    WrittenOff = 4,
    ReturnedToSource = 5,
    UnderInvestigation = 6,
}

/// <summary>
/// A multi-step inter-warehouse transfer (spec §15). The point of the extra states is custody:
/// between dispatch and receipt the stock is in <see cref="StockStatus.InTransit"/>, available to
/// neither the sending nor the receiving store, so it cannot be issued twice or vanish silently.
///
/// Sender and receiver are recorded independently (spec §15.3). A transfer confirmed by the same
/// person who dispatched it proves nothing about whether it arrived.
/// </summary>
public sealed class StockTransfer : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SourceWarehouseId { get; private set; }

    public Guid DestinationWarehouseId { get; private set; }

    public StockTransferStatus Status { get; private set; } = StockTransferStatus.Draft;

    /// <summary>The requisition this transfer fulfils, when it came from one.</summary>
    public Guid? DepartmentRequisitionId { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public Guid? DispatchedByUserId { get; private set; }

    public DateTimeOffset? DispatchedAt { get; private set; }

    public Guid? ReceivedByUserId { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<StockTransferLine> _lines = [];

    public IReadOnlyCollection<StockTransferLine> Lines => _lines.AsReadOnly();

    private StockTransfer()
    {
    }

    public static StockTransfer Create(
        Func<Guid, string> numberFactory,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        Guid? departmentRequisitionId = null,
        string? referenceNumber = null,
        Guid? requestedByUserId = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (sourceWarehouseId == Guid.Empty)
            throw new ArgumentException("Source warehouse is required.", nameof(sourceWarehouseId));

        if (destinationWarehouseId == Guid.Empty)
            throw new ArgumentException("Destination warehouse is required.", nameof(destinationWarehouseId));

        if (sourceWarehouseId == destinationWarehouseId)
            throw new ArgumentException("Source and destination warehouses must be different.", nameof(destinationWarehouseId));

        var transfer = new StockTransfer
        {
            SourceWarehouseId = sourceWarehouseId,
            DestinationWarehouseId = destinationWarehouseId,
            DepartmentRequisitionId = departmentRequisitionId,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            RequestedByUserId = requestedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = StockTransferStatus.Draft,
        };

        var number = numberFactory(transfer.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Transfer number is required.", nameof(numberFactory));

        transfer.Number = number.Trim();

        return transfer;
    }

    public StockTransferLine AddLine(
        Guid itemId,
        decimal quantity,
        Guid? stockLotId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        Guid? sourceLocationId = null,
        Guid? destinationLocationId = null)
    {
        if (Status is not (StockTransferStatus.Draft or StockTransferStatus.Approved))
            throw new InvalidOperationException($"Cannot add lines to a transfer in {Status} status.");

        var line = StockTransferLine.Create(
            itemId, quantity, stockLotId, lotNumber, expiryDate, sourceLocationId, destinationLocationId);

        _lines.Add(line);

        return line;
    }

    public decimal TotalDispatchedQuantity => _lines.Sum(l => l.DispatchedQuantity);

    public decimal TotalReceivedQuantity => _lines.Sum(l => l.ReceivedQuantity);

    /// <summary>Quantity that left the source but has not been accounted for at the destination.</summary>
    public decimal TotalVarianceQuantity => TotalDispatchedQuantity - TotalReceivedQuantity;

    public bool HasDiscrepancy => _lines.Any(l => l.HasDiscrepancy);

    public void Submit()
    {
        if (Status != StockTransferStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a transfer in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A transfer needs at least one line.");

        Status = StockTransferStatus.Requested;
    }

    public void MarkPendingExternalApproval()
    {
        if (Status != StockTransferStatus.Requested)
            throw new InvalidOperationException($"Cannot route a transfer in {Status} status for approval.");

        Status = StockTransferStatus.PendingExternalApproval;
    }

    /// <summary>Idempotent against a replayed workflow outcome, like the requisition's equivalent.</summary>
    public void RecordApprovalOutcome(bool approved)
    {
        if (Status is StockTransferStatus.Approved or StockTransferStatus.Rejected)
            return;

        if (Status is not (StockTransferStatus.Requested or StockTransferStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot record an approval outcome for a transfer in {Status} status.");

        Status = approved ? StockTransferStatus.Approved : StockTransferStatus.Rejected;
    }

    public void MarkPicked()
    {
        if (Status != StockTransferStatus.Approved)
            throw new InvalidOperationException($"Cannot mark a transfer in {Status} status as picked.");

        Status = StockTransferStatus.Picked;
    }

    /// <summary>Records what actually went onto the vehicle for one line.</summary>
    public void RecordDispatch(Guid lineId, decimal quantity)
    {
        if (Status is not (StockTransferStatus.Approved or StockTransferStatus.Picked))
            throw new InvalidOperationException($"Cannot dispatch against a transfer in {Status} status.");

        Line(lineId).RecordDispatch(quantity);
    }

    /// <summary>
    /// Closes out dispatch: the stock has left the source and is in transit, belonging to neither
    /// store until someone at the destination confirms it.
    /// </summary>
    public void MarkDispatched(Guid dispatchedByUserId, DateTimeOffset dispatchedAt)
    {
        if (Status is not (StockTransferStatus.Approved or StockTransferStatus.Picked))
            throw new InvalidOperationException($"Cannot dispatch a transfer in {Status} status.");

        if (TotalDispatchedQuantity <= 0)
            throw new InvalidOperationException("Nothing has been dispatched on this transfer.");

        DispatchedByUserId = dispatchedByUserId;
        DispatchedAt = dispatchedAt;
        Status = StockTransferStatus.InTransit;
    }

    /// <summary>Records what the destination actually counted for one line.</summary>
    public void RecordReceipt(Guid lineId, decimal quantity)
    {
        if (Status != StockTransferStatus.InTransit)
            throw new InvalidOperationException($"Cannot receive against a transfer in {Status} status.");

        Line(lineId).RecordReceipt(quantity);
    }

    /// <summary>
    /// The destination confirms custody (spec §15.3), and any shortfall becomes a recorded
    /// discrepancy rather than a silent loss. Raises
    /// <see cref="TransferDiscrepancyDetectedDomainEvent"/> when dispatched and received disagree.
    /// </summary>
    public void ConfirmReceipt(Guid receivedByUserId, DateTimeOffset receivedAt)
    {
        if (Status != StockTransferStatus.InTransit)
            throw new InvalidOperationException($"Cannot confirm receipt of a transfer in {Status} status.");

        if (receivedByUserId == DispatchedByUserId)
        {
            throw new InvalidOperationException(
                "The person who dispatched this transfer cannot also confirm its receipt; an independent receiver is required.");
        }

        ReceivedByUserId = receivedByUserId;
        ReceivedAt = receivedAt;
        Status = StockTransferStatus.Received;

        if (HasDiscrepancy)
        {
            AddDomainEvent(new TransferDiscrepancyDetectedDomainEvent(
                Id, Number, SourceWarehouseId, DestinationWarehouseId, TotalDispatchedQuantity, TotalReceivedQuantity));
        }
    }

    /// <summary>Settles one line's discrepancy — accepted, found, written off, or still being chased.</summary>
    public void ResolveDiscrepancy(Guid lineId, TransferDiscrepancyResolution resolution, string? note)
    {
        if (Status is not (StockTransferStatus.Received or StockTransferStatus.Closed))
            throw new InvalidOperationException($"Cannot resolve a discrepancy on a transfer in {Status} status.");

        Line(lineId).ResolveDiscrepancy(resolution, note);
    }

    /// <summary>
    /// Closes the transfer. An unresolved discrepancy blocks closure: the whole reason the variance
    /// was recorded is that somebody has to account for it.
    /// </summary>
    public void Close()
    {
        if (Status != StockTransferStatus.Received)
            throw new InvalidOperationException($"Cannot close a transfer in {Status} status.");

        if (_lines.Any(l => l.HasUnresolvedDiscrepancy))
            throw new InvalidOperationException("Every discrepancy must be resolved before the transfer can be closed.");

        Status = StockTransferStatus.Closed;
    }

    public void Cancel()
    {
        if (Status is not (StockTransferStatus.Draft or StockTransferStatus.Requested
            or StockTransferStatus.PendingExternalApproval or StockTransferStatus.Approved or StockTransferStatus.Picked))
        {
            throw new InvalidOperationException($"Cannot cancel a transfer in {Status} status.");
        }

        Status = StockTransferStatus.Cancelled;
    }

    private StockTransferLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException("That line is not on this transfer.");
}

/// <summary>One line of a multi-step transfer (spec §15).</summary>
public sealed class StockTransferLine : AuditableEntity
{
    public Guid StockTransferId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>What the transfer set out to move.</summary>
    public decimal Quantity { get; private set; }

    public decimal DispatchedQuantity { get; private set; }

    public decimal ReceivedQuantity { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public Guid? SourceLocationId { get; private set; }

    public Guid? DestinationLocationId { get; private set; }

    public TransferDiscrepancyResolution DiscrepancyResolution { get; private set; } = TransferDiscrepancyResolution.Pending;

    public string? DiscrepancyNote { get; private set; }

    private StockTransferLine()
    {
    }

    internal static StockTransferLine Create(
        Guid itemId,
        decimal quantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        Guid? sourceLocationId,
        Guid? destinationLocationId)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Transfer quantity must be positive.");

        return new StockTransferLine
        {
            ItemId = itemId,
            Quantity = quantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            SourceLocationId = sourceLocationId,
            DestinationLocationId = destinationLocationId,
        };
    }

    /// <summary>Quantity that left the source and has not been accounted for at the destination.</summary>
    public decimal VarianceQuantity => DispatchedQuantity - ReceivedQuantity;

    public bool HasDiscrepancy => DispatchedQuantity > 0 && VarianceQuantity != 0;

    public bool HasUnresolvedDiscrepancy =>
        HasDiscrepancy && DiscrepancyResolution == TransferDiscrepancyResolution.Pending;

    internal void RecordDispatch(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Dispatched quantity must be positive.");

        if (DispatchedQuantity + quantity > Quantity)
        {
            throw new InvalidOperationException(
                $"Cannot dispatch {quantity}; only {Quantity - DispatchedQuantity} remains on this line.");
        }

        DispatchedQuantity += quantity;
    }

    internal void RecordReceipt(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        if (ReceivedQuantity + quantity > DispatchedQuantity)
        {
            throw new InvalidOperationException(
                $"Cannot receive {quantity}; only {DispatchedQuantity - ReceivedQuantity} is still in transit on this line.");
        }

        ReceivedQuantity += quantity;
    }

    internal void ResolveDiscrepancy(TransferDiscrepancyResolution resolution, string? note)
    {
        if (!HasDiscrepancy)
            throw new InvalidOperationException("This line has no discrepancy to resolve.");

        if (resolution == TransferDiscrepancyResolution.Pending)
            throw new ArgumentException("Pending is the unresolved state; choose how the variance was settled.", nameof(resolution));

        DiscrepancyResolution = resolution;
        DiscrepancyNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
