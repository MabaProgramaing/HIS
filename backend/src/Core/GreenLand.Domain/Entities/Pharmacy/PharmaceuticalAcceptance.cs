using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Which medication lines a facility wants a pharmacist to accept before they are dispensed (spec §11).</summary>
public enum PharmaceuticalAcceptanceScope
{
    /// <summary>Inventory's own quality inspection is the only gate.</summary>
    None = 0,

    /// <summary>Controlled and high-alert medications only — where a wrong product does the most harm.</summary>
    ControlledAndHighAlert = 1,

    /// <summary>Anything that must stay refrigerated, because the arrival temperature is unrecoverable evidence.</summary>
    ColdChain = 2,

    /// <summary>Every medication line on every receipt.</summary>
    AllMedications = 3,
}

public enum PharmaceuticalAcceptanceOutcome
{
    /// <summary>Waiting for a pharmacist. The lot is not dispensable while a row sits here.</summary>
    Pending = 1,

    Accepted = 2,

    Rejected = 3,
}

/// <summary>
/// One pharmacist's acceptance decision on one received medication lot (spec §11: "Goods receipt
/// quality/quantity remains Inventory/Procurement responsibility; Pharmacy may perform or record
/// pharmaceutical acceptance/verification when policy requires it").
///
/// **What this is not.** It is not a second hold on the same quantity. Inventory already receives
/// into <see cref="Inventory.StockStatus.PendingInspection"/> and its quality inspection is what
/// releases stock to Available; putting a second hold on the same units would give two modules two
/// release paths over one number, which is how balances drift. This gate sits at the *dispensing*
/// boundary instead: while a row here is <see cref="PharmaceuticalAcceptanceOutcome.Pending"/> or
/// <see cref="PharmaceuticalAcceptanceOutcome.Rejected"/>, the pharmacy will not select that lot
/// (HIS-073), whatever Inventory says about it. A rejection additionally asks Inventory to quarantine
/// what is left, because at that point the stock should not be available to anyone.
///
/// The checks are separate booleans rather than a free-text note so the record answers "what was
/// actually verified" years later, and so a policy can require a particular one.
/// </summary>
public sealed class PharmaceuticalAcceptance : AuditableEntity
{
    public Guid GoodsReceiptId { get; private set; }

    public Guid GoodsReceiptLineId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>The lot that arrived; null only when the receipt line carried no lot at all.</summary>
    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    /// <summary>What the receipt says arrived, in the item's stock unit — the quantity a rejection quarantines.</summary>
    public decimal ReceivedQuantity { get; private set; }

    /// <summary>The manufacturer the pharmacy approved for this product, as it stood when the row was raised.</summary>
    public Guid? ExpectedManufacturerId { get; private set; }

    /// <summary>The manufacturer the delivery actually carried.</summary>
    public Guid? ReceivedManufacturerId { get; private set; }

    public bool RequiresColdChainEvidence { get; private set; }

    public bool RequiresCertificateOfAnalysis { get; private set; }

    public PharmaceuticalAcceptanceOutcome Outcome { get; private set; } = PharmaceuticalAcceptanceOutcome.Pending;

    // ---- The checks, as recorded by the pharmacist ------------------------------------------------

    public bool ManufacturerApproved { get; private set; }

    public bool ColdChainEvidenceSeen { get; private set; }

    public bool CertificateOfAnalysisSeen { get; private set; }

    public bool LotAndExpiryLegible { get; private set; }

    /// <summary>Structured reason, required on a rejection (a catalogue item, never free text).</summary>
    public Guid? RejectionReasonItemId { get; private set; }

    /// <summary>Optional narrative beside the structured checks — what the pharmacist saw, not what they decided.</summary>
    public string? Comments { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>The Inventory quarantine movement a rejection posted, when one was posted.</summary>
    public Guid? QuarantineTransactionId { get; private set; }

    public bool IsPending => Outcome is PharmaceuticalAcceptanceOutcome.Pending;

    /// <summary>A lot may be dispensed only once a pharmacist has accepted it.</summary>
    public bool BlocksDispensing => Outcome is not PharmaceuticalAcceptanceOutcome.Accepted;

    private PharmaceuticalAcceptance()
    {
    }

    public static PharmaceuticalAcceptance Raise(
        Guid goodsReceiptId,
        Guid goodsReceiptLineId,
        Guid inventoryItemId,
        Guid warehouseId,
        Guid medicationProductId,
        Guid medicationConceptId,
        decimal receivedQuantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        Guid? expectedManufacturerId,
        Guid? receivedManufacturerId,
        bool requiresColdChainEvidence,
        bool requiresCertificateOfAnalysis)
    {
        if (goodsReceiptId == Guid.Empty)
            throw new ArgumentException("A goods receipt is required.", nameof(goodsReceiptId));

        if (goodsReceiptLineId == Guid.Empty)
            throw new ArgumentException("A goods receipt line is required.", nameof(goodsReceiptLineId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A medication product is required.", nameof(medicationProductId));

        if (receivedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(receivedQuantity), "Received quantity must be positive.");

        return new PharmaceuticalAcceptance
        {
            GoodsReceiptId = goodsReceiptId,
            GoodsReceiptLineId = goodsReceiptLineId,
            InventoryItemId = inventoryItemId,
            WarehouseId = warehouseId,
            MedicationProductId = medicationProductId,
            MedicationConceptId = medicationConceptId,
            ReceivedQuantity = receivedQuantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            ExpectedManufacturerId = expectedManufacturerId,
            ReceivedManufacturerId = receivedManufacturerId,
            RequiresColdChainEvidence = requiresColdChainEvidence,
            RequiresCertificateOfAnalysis = requiresCertificateOfAnalysis,
            Outcome = PharmaceuticalAcceptanceOutcome.Pending,
        };
    }

    /// <summary>
    /// A pharmacist accepts the lot. Every check the policy demanded has to be recorded as seen:
    /// accepting while saying the cold chain was never evidenced is not an acceptance, it is a
    /// contradiction, and the caller is told which check is missing.
    /// </summary>
    public void Accept(
        bool manufacturerApproved,
        bool coldChainEvidenceSeen,
        bool certificateOfAnalysisSeen,
        bool lotAndExpiryLegible,
        Guid decidedByUserId,
        DateTimeOffset decidedAt,
        string? comments = null)
    {
        EnsurePending();

        if (!manufacturerApproved)
            throw new InvalidOperationException("The manufacturer must be approved before the lot can be accepted.");

        if (!lotAndExpiryLegible)
            throw new InvalidOperationException("The lot number and expiry must be legible before the lot can be accepted.");

        if (RequiresColdChainEvidence && !coldChainEvidenceSeen)
            throw new InvalidOperationException("This product needs cold-chain evidence on arrival before it can be accepted.");

        if (RequiresCertificateOfAnalysis && !certificateOfAnalysisSeen)
            throw new InvalidOperationException("This product needs a certificate of analysis before it can be accepted.");

        ManufacturerApproved = manufacturerApproved;
        ColdChainEvidenceSeen = coldChainEvidenceSeen;
        CertificateOfAnalysisSeen = certificateOfAnalysisSeen;
        LotAndExpiryLegible = lotAndExpiryLegible;
        Outcome = PharmaceuticalAcceptanceOutcome.Accepted;
        Record(decidedByUserId, decidedAt, comments);
    }

    /// <summary>
    /// A pharmacist refuses the lot, with a structured reason. The checks are recorded as they were
    /// found — a rejection is precisely the case where "manufacturer not approved" or "expiry
    /// illegible" is the fact worth keeping.
    /// </summary>
    public void Reject(
        Guid rejectionReasonItemId,
        bool manufacturerApproved,
        bool coldChainEvidenceSeen,
        bool certificateOfAnalysisSeen,
        bool lotAndExpiryLegible,
        Guid decidedByUserId,
        DateTimeOffset decidedAt,
        string? comments = null)
    {
        EnsurePending();

        if (rejectionReasonItemId == Guid.Empty)
            throw new ArgumentException("A rejection needs a reason.", nameof(rejectionReasonItemId));

        ManufacturerApproved = manufacturerApproved;
        ColdChainEvidenceSeen = coldChainEvidenceSeen;
        CertificateOfAnalysisSeen = certificateOfAnalysisSeen;
        LotAndExpiryLegible = lotAndExpiryLegible;
        RejectionReasonItemId = rejectionReasonItemId;
        Outcome = PharmaceuticalAcceptanceOutcome.Rejected;
        Record(decidedByUserId, decidedAt, comments);
    }

    /// <summary>Links the quarantine movement a rejection produced, so the ledger row and the decision can be read together.</summary>
    public void AttachQuarantine(Guid transactionId) => QuarantineTransactionId = transactionId;

    private void Record(Guid decidedByUserId, DateTimeOffset decidedAt, string? comments)
    {
        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision must be recorded by a signed-in user.", nameof(decidedByUserId));

        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
        Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
    }

    private void EnsurePending()
    {
        if (!IsPending)
            throw new InvalidOperationException($"This lot was already {Outcome.ToString().ToLowerInvariant()}.");
    }
}
