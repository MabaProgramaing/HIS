using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Why stock is being destroyed. Drives which regulated waste stream it belongs to.</summary>
public enum DisposalReason
{
    Expired = 1,
    Damaged = 2,
    Contaminated = 3,
    Recalled = 4,
    TemperatureExcursion = 5,
    FailedInspection = 6,
    OpenedUnused = 7,
    Other = 8,
}

/// <summary>
/// The waste stream the goods must leave the hospital through (spec §21.2). This is not cosmetic:
/// pharmaceutical, cytotoxic, and sharps waste are each subject to different handling and different
/// destruction evidence, and getting it wrong is a regulatory failure rather than a stock error.
/// </summary>
public enum DisposalMethod
{
    GeneralWaste = 1,
    PharmaceuticalWaste = 2,
    CytotoxicWaste = 3,
    Sharps = 4,
    Incineration = 5,
    ReturnToManufacturer = 6,
    RegulatoryHandover = 7,
}

public enum DisposalRequestStatus
{
    Draft = 1,
    Submitted = 2,
    PendingExternalApproval = 3,
    Approved = 4,
    Disposed = 5,
    Rejected = 6,
    Cancelled = 7,
}

/// <summary>
/// A request to destroy stock, and the record of that destruction (spec §21.2, §34).
///
/// Disposal is the one movement that cannot be undone by another movement — once goods are
/// incinerated there is nothing to reverse — so the authorization comes <em>before</em> the ledger
/// entry, never after. Nothing leaves the balance until someone with the authority to approve
/// destruction has done so; <see cref="MarkDisposed"/> refuses to run from any status but
/// <see cref="DisposalRequestStatus.Approved"/>. Large or regulated disposals route through the
/// shared workflow platform (<c>inventory-disposal-approval</c>); the rest can be approved inline by
/// a user holding <c>inventory:disposals:approve</c>.
///
/// The destruction evidence — witness, certificate reference, method — is captured on the record
/// rather than in a note, because it is what an inspector asks for and a free-text field cannot be
/// queried when they do.
/// </summary>
public sealed class DisposalRequest : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public Guid? StockSerialId { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid UomId { get; private set; }

    /// <summary>The status the doomed stock currently sits in — usually Quarantine, Damaged or Expired.</summary>
    public StockStatus SourceStockStatus { get; private set; }

    public DisposalReason Reason { get; private set; }

    public DisposalMethod Method { get; private set; }

    public DisposalRequestStatus Status { get; private set; }

    public string Justification { get; private set; } = null!;

    /// <summary>Estimated value written off — the routing fact an approval threshold is set against.</summary>
    public decimal? EstimatedValue { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    // --- Destruction evidence, populated only once the goods are actually destroyed. ---

    public DateTimeOffset? DisposedAt { get; private set; }

    public Guid? DisposedByUserId { get; private set; }

    /// <summary>Second person who watched it happen. Regulated streams should not be single-signed.</summary>
    public Guid? WitnessedByUserId { get; private set; }

    /// <summary>Certificate of destruction / waste-transfer note reference from the disposal contractor.</summary>
    public string? DestructionCertificateReference { get; private set; }

    /// <summary>The DisposalOut ledger entry this request produced, once posted.</summary>
    public Guid? PostedTransactionId { get; private set; }

    public string? Notes { get; private set; }

    private DisposalRequest()
    {
    }

    public static DisposalRequest Create(
        Func<Guid, string> numberFactory,
        Guid itemId,
        decimal quantity,
        Guid uomId,
        Guid warehouseId,
        DisposalReason reason,
        DisposalMethod method,
        string justification,
        DateTimeOffset requestedAt,
        StockStatus sourceStockStatus = StockStatus.Quarantine,
        Guid? locationId = null,
        Guid? stockLotId = null,
        string? lotNumber = null,
        Guid? stockSerialId = null,
        decimal? estimatedValue = null,
        Guid? requestedByUserId = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Disposal quantity must be positive.");

        if (string.IsNullOrWhiteSpace(justification))
            throw new ArgumentException("A disposal needs a justification.", nameof(justification));

        if (estimatedValue is < 0)
            throw new ArgumentOutOfRangeException(nameof(estimatedValue), "Estimated value cannot be negative.");

        var request = new DisposalRequest
        {
            ItemId = itemId,
            Quantity = quantity,
            UomId = uomId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            StockSerialId = stockSerialId,
            SourceStockStatus = sourceStockStatus,
            Reason = reason,
            Method = method,
            Status = DisposalRequestStatus.Draft,
            Justification = justification.Trim(),
            EstimatedValue = estimatedValue,
            RequestedByUserId = requestedByUserId,
            RequestedAt = requestedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        var number = numberFactory(request.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Disposal number is required.", nameof(numberFactory));
        request.Number = number.Trim();

        return request;
    }

    /// <summary>Submits the request for approval, raising the event the workflow start seam listens for.</summary>
    public void Submit()
    {
        if (Status != DisposalRequestStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a disposal request in {Status} status.");

        Status = DisposalRequestStatus.Submitted;
        AddDomainEvent(new DisposalRequestedDomainEvent(
            Id, Number, ItemId, WarehouseId, Quantity, Reason.ToString(), Method.ToString(), EstimatedValue));
    }

    /// <summary>Marks that the request is now waiting on the external workflow platform's decision.</summary>
    public void MarkPendingExternalApproval()
    {
        if (Status != DisposalRequestStatus.Submitted)
            throw new InvalidOperationException($"Cannot send a disposal request in {Status} status for approval.");

        Status = DisposalRequestStatus.PendingExternalApproval;
    }

    /// <summary>Authorizes destruction — inline by a privileged user, or on a positive workflow outcome.</summary>
    /// <summary>
    /// Whether this user is the one who asked for the stock to be destroyed (HIS-190).
    ///
    /// <para>
    /// <b>The "is not null" half is the point, not a nicety.</b> A request with no recorded requester —
    /// every row raised before that field existed, and the pharmacy path below, which creates and approves
    /// in one call without one — must not be refused: <b>a missing requester is not evidence that this
    /// approver was the requester.</b> Ported from <c>JournalEntry</c>'s maker-checker, which had the same
    /// problem with its own historical rows.
    /// </para>
    /// </summary>
    public bool IsRequestedBy(Guid? userId) =>
        RequestedByUserId is not null && userId == RequestedByUserId;

    /// <param name="approvedByUserId">Who authorised the destruction. May be null on paths where no human
    /// approver exists — the workflow platform's outcome, and the pharmacy gateway where the authorisation
    /// happened on the caller's side.</param>
    public void Approve(Guid? approvedByUserId, DateTimeOffset approvedAt)
    {
        if (Status is not (DisposalRequestStatus.Submitted or DisposalRequestStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot approve a disposal request in {Status} status.");

        // TWO-PERSON CONTROL, ENFORCED RATHER THAN DESCRIBED (HIS-190). The approve handler's own doc
        // comment has always said "the person who wants stock gone should not be the only person who agrees
        // it should go" -- and that was carried by requiring a DIFFERENT PERMISSION, which one person can
        // hold both of. Destruction is irreversible, so the comment was the specification and nothing
        // implemented it: the same shape HIS-151 found on the controlled-drug destruction chain.
        //
        // It lives here rather than only in the handler because THREE call sites approve a disposal -- the
        // command handler, the workflow outcome handler, and InventoryStockGateway's pharmacy path -- and a
        // rule with no single home is a rule the second door does not have (HIS-177). The other two are
        // unaffected by construction: the workflow passes a null approver, and the gateway creates its
        // request without a requester, so IsRequestedBy is false for both.
        if (IsRequestedBy(approvedByUserId))
        {
            throw new InvalidOperationException(
                "The person who requested a disposal cannot approve it; destruction needs a second person.");
        }

        Status = DisposalRequestStatus.Approved;
        ApprovedByUserId = approvedByUserId;
        ApprovedAt = approvedAt;
        RejectionReason = null;
    }

    public void Reject(string? reason)
    {
        if (Status is not (DisposalRequestStatus.Submitted or DisposalRequestStatus.PendingExternalApproval))
            throw new InvalidOperationException($"Cannot reject a disposal request in {Status} status.");

        Status = DisposalRequestStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>
    /// Records that the goods were physically destroyed and links the DisposalOut ledger entry.
    ///
    /// Only an approved request gets here. This is the guard that matters in the whole aggregate:
    /// destruction is irreversible, so an unapproved disposal is not a state to be corrected later —
    /// the stock is simply gone, and no reversing entry can bring it back.
    /// </summary>
    public void MarkDisposed(
        Guid postedTransactionId,
        DateTimeOffset disposedAt,
        Guid? disposedByUserId = null,
        Guid? witnessedByUserId = null,
        string? destructionCertificateReference = null)
    {
        if (Status != DisposalRequestStatus.Approved)
            throw new InvalidOperationException(
                $"Stock cannot be disposed of from {Status} status; destruction requires an approved request.");

        if (postedTransactionId == Guid.Empty)
            throw new ArgumentException("The posted ledger entry is required.", nameof(postedTransactionId));

        if (witnessedByUserId is not null && witnessedByUserId == disposedByUserId)
            throw new ArgumentException("The witness must be someone other than the person disposing of the stock.", nameof(witnessedByUserId));

        Status = DisposalRequestStatus.Disposed;
        PostedTransactionId = postedTransactionId;
        DisposedAt = disposedAt;
        DisposedByUserId = disposedByUserId;
        WitnessedByUserId = witnessedByUserId;
        DestructionCertificateReference = string.IsNullOrWhiteSpace(destructionCertificateReference)
            ? null
            : destructionCertificateReference.Trim();

        AddDomainEvent(new StockDisposedDomainEvent(
            Id, Number, ItemId, WarehouseId, StockLotId, Quantity, Reason.ToString(), Method.ToString(), disposedAt));
    }

    /// <summary>Withdraws a request before the goods are destroyed. A disposed request cannot be cancelled.</summary>
    public void Cancel()
    {
        if (Status is DisposalRequestStatus.Disposed or DisposalRequestStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a disposal request in {Status} status.");

        Status = DisposalRequestStatus.Cancelled;
    }
}
