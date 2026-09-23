using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Where a destruction batch has got to (spec §28; HIS-124).</summary>
public enum DestructionBatchStatus
{
    /// <summary>Lines are being added. Nothing has left the shelf.</summary>
    Draft = 1,

    /// <summary>Authorised, with a witness where policy demands one. Nothing has been posted yet.</summary>
    Authorised = 2,

    /// <summary>Destroyed: every line's disposal is posted and the stock is gone.</summary>
    Destroyed = 3,

    /// <summary>Abandoned before anything was destroyed. Kept, never deleted.</summary>
    Cancelled = 4,
}

/// <summary>
/// A batch of non-controlled stock destroyed together (spec §28; HIS-124).
///
/// <para>
/// <b>Non-controlled destruction is as auditable as controlled.</b> HIS-090 built that trail for
/// controlled drugs only, and everything else — expired stock, damage, a fridge that failed
/// overnight — left the shelf with nothing but an adjustment behind it. This is the same shape for
/// the rest: a batch, a coded reason per line, signatures, the Inventory movement, and a
/// certificate.
/// </para>
///
/// <para>
/// <b>A batch, not a row per item</b>, because that is how destruction actually happens: a trolley
/// of expired stock is burned in one visit by one person with one witness, and a certificate names
/// the batch. Per-item rows would make the witness sign forty times for one act.
/// </para>
///
/// <para>
/// <b>The stock leaves when the batch is destroyed, not when it is drafted.</b> A drafted line is a
/// plan; a disposal has no reversing entry, so nothing is posted until somebody signs.
/// </para>
/// </summary>
public sealed class DestructionBatch : AuditableEntity
{
    private readonly List<DestructionBatchLine> _lines = [];

    public string Number { get; private set; } = null!;

    public Guid PharmacyLocationId { get; private set; }

    public DestructionBatchStatus Status { get; private set; }

    /// <summary>How it was destroyed, from Inventory's own method enum so the two records agree.</summary>
    public DisposalMethod Method { get; private set; }

    public DateTimeOffset CreatedOn { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset? AuthorisedAt { get; private set; }

    public Guid? AuthorisedByUserId { get; private set; }

    /// <summary>The person who watched it. Null only where policy does not require one.</summary>
    public Guid? WitnessUserId { get; private set; }

    public DateTimeOffset? DestroyedAt { get; private set; }

    public Guid? DestroyedByUserId { get; private set; }

    /// <summary>
    /// The certificate as an HIS-092 attachment (spec §44). A document with a hash, a scan and a
    /// classification, rather than a string somebody typed — which is what a certificate has to be
    /// if an inspector is ever going to be shown it.
    /// </summary>
    public Guid? CertificateAttachmentId { get; private set; }

    /// <summary>
    /// The certificate reference as it was recorded before attachments existed, kept readable
    /// beside the new field (HIS-124). Never silently dropped: an old batch's paper certificate
    /// number is the only evidence that batch has.
    /// </summary>
    public string? CertificateReference { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<DestructionBatchLine> Lines => _lines.AsReadOnly();

    public bool IsOpen => Status is DestructionBatchStatus.Draft or DestructionBatchStatus.Authorised;

    public decimal TotalQuantity => _lines.Sum(l => l.Quantity);

    public int LineCount => _lines.Count;

    private DestructionBatch()
    {
    }

    public static DestructionBatch Open(
        string number,
        Guid pharmacyLocationId,
        DisposalMethod method,
        DateTimeOffset createdOn,
        Guid createdByUserId,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A destruction batch is numbered.", nameof(number));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("A creating user is required.", nameof(createdByUserId));

        return new DestructionBatch
        {
            Number = number.Trim(),
            PharmacyLocationId = pharmacyLocationId,
            Method = method,
            Status = DestructionBatchStatus.Draft,
            CreatedOn = createdOn,
            CreatedByUserId = createdByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public DestructionBatchLine AddLine(
        Guid medicationProductId,
        Guid inventoryItemId,
        Guid warehouseId,
        decimal quantity,
        DisposalReason reason,
        Guid? stockLotId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        Guid? reasonItemId = null)
    {
        if (Status is not DestructionBatchStatus.Draft)
            throw new InvalidOperationException($"Lines cannot be added to a '{Status}' batch.");

        var line = DestructionBatchLine.Create(
            Id, medicationProductId, inventoryItemId, warehouseId, quantity, reason,
            stockLotId, lotNumber, expiryDate, reasonItemId);

        _lines.Add(line);

        return line;
    }

    public void RemoveLine(DestructionBatchLine line)
    {
        if (Status is not DestructionBatchStatus.Draft)
            throw new InvalidOperationException($"Lines cannot be removed from a '{Status}' batch.");

        _lines.Remove(line);
    }

    /// <summary>
    /// Authorises the batch for destruction.
    ///
    /// <para>
    /// <b>The witness rule is the point of this method.</b> Where policy requires one, a witness is
    /// mandatory <i>and</i> must be somebody other than the person authorising — a signature from
    /// the same person twice is not a second pair of eyes, and that is the failure this exists to
    /// prevent. Same rule the controlled path enforces (HIS-090).
    /// </para>
    /// </summary>
    public void Authorise(
        DateTimeOffset at, Guid authorisedByUserId, Guid? witnessUserId, bool witnessRequired)
    {
        if (Status is not DestructionBatchStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' batch cannot be authorised.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("An empty batch has nothing to destroy.");

        if (authorisedByUserId == Guid.Empty)
            throw new ArgumentException("An authorising user is required.", nameof(authorisedByUserId));

        if (witnessRequired && witnessUserId is null)
            throw new ArgumentException("Policy requires a witness for this destruction.", nameof(witnessUserId));

        if (witnessUserId is { } witness)
        {
            if (witness == Guid.Empty)
                throw new ArgumentException("A witness must be a real user.", nameof(witnessUserId));

            if (witness == authorisedByUserId)
            {
                throw new ArgumentException(
                    "A witness must be someone other than the person authorising the destruction.",
                    nameof(witnessUserId));
            }
        }

        Status = DestructionBatchStatus.Authorised;
        AuthorisedAt = at;
        AuthorisedByUserId = authorisedByUserId;
        WitnessUserId = witnessUserId;
    }

    /// <summary>
    /// Records that the batch was actually destroyed. Only from Authorised: the disposal legs are
    /// posted around this call, and they cannot be undone.
    /// </summary>
    public void MarkDestroyed(DateTimeOffset at, Guid destroyedByUserId)
    {
        if (Status is not DestructionBatchStatus.Authorised)
            throw new InvalidOperationException($"A '{Status}' batch cannot be destroyed.");

        if (destroyedByUserId == Guid.Empty)
            throw new ArgumentException("A destroying user is required.", nameof(destroyedByUserId));

        if (_lines.Exists(l => l.InventoryTransactionId is null))
            throw new InvalidOperationException("Every line must have its disposal posted before the batch is destroyed.");

        Status = DestructionBatchStatus.Destroyed;
        DestroyedAt = at;
        DestroyedByUserId = destroyedByUserId;
    }

    /// <summary>
    /// Attaches the certificate document. Allowed after destruction, because a certificate is
    /// usually signed and scanned afterwards — refusing it then would mean the batch never gets one.
    /// </summary>
    public void AttachCertificate(Guid attachmentId)
    {
        if (attachmentId == Guid.Empty)
            throw new ArgumentException("A certificate document is required.", nameof(attachmentId));

        if (Status is DestructionBatchStatus.Cancelled)
            throw new InvalidOperationException("A cancelled batch has no certificate.");

        CertificateAttachmentId = attachmentId;
    }

    /// <summary>The legacy free-text reference, for a batch recorded before attachments existed.</summary>
    public void RecordCertificateReference(string reference) =>
        CertificateReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();

    public void Cancel()
    {
        if (Status is DestructionBatchStatus.Destroyed)
            throw new InvalidOperationException("A destroyed batch cannot be cancelled: the stock is gone.");

        Status = DestructionBatchStatus.Cancelled;
    }
}

/// <summary>
/// One item destroyed in a batch (spec §28; HIS-124).
///
/// <para>
/// The reason is <b>per line</b>, not per batch: a trolley going to the incinerator holds expired
/// stock, damaged stock and a fridge failure's worth of vaccine, and a waste report that says they
/// were all "expired" is a report nobody can act on.
/// </para>
/// </summary>
public sealed class DestructionBatchLine : AuditableEntity
{
    public Guid DestructionBatchId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>The Inventory item, because that is what the ledger moves.</summary>
    public Guid InventoryItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Why this line is being destroyed, from Inventory's own reason enum.</summary>
    public DisposalReason Reason { get; private set; }

    /// <summary>A coded reason from the pharmacy waste catalogue, where one adds detail the enum cannot.</summary>
    public Guid? ReasonItemId { get; private set; }

    /// <summary>The DisposalOut movement. Null until the batch is destroyed — a drafted line is a plan.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>Inventory's own disposal record, so its waste report and the pharmacy's agree.</summary>
    public Guid? DisposalRequestId { get; private set; }

    private DestructionBatchLine()
    {
    }

    internal static DestructionBatchLine Create(
        Guid destructionBatchId,
        Guid medicationProductId,
        Guid inventoryItemId,
        Guid warehouseId,
        decimal quantity,
        DisposalReason reason,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        Guid? reasonItemId)
    {
        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An inventory item is required.", nameof(inventoryItemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("A warehouse is required.", nameof(warehouseId));

        if (quantity <= 0)
            throw new ArgumentException("A destruction line records a positive quantity.", nameof(quantity));

        return new DestructionBatchLine
        {
            DestructionBatchId = destructionBatchId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            WarehouseId = warehouseId,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            Quantity = quantity,
            Reason = reason,
            ReasonItemId = reasonItemId,
        };
    }

    /// <summary>Records the movement that actually removed the stock.</summary>
    public void RecordDisposal(Guid inventoryTransactionId, Guid disposalRequestId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("A disposal movement is required.", nameof(inventoryTransactionId));

        InventoryTransactionId = inventoryTransactionId;
        DisposalRequestId = disposalRequestId;
    }

    /// <summary>The idempotency key for this line's write-off. Stable, so a retry cannot destroy twice.</summary>
    public string SourceKey => $"DESTRUCTION:{DestructionBatchId:N}:{Id:N}";
}
