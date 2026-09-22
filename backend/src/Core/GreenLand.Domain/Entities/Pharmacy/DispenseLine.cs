using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One product/lot drawn for a dispense (spec §24, §10). Carries the whole traceability chain the
/// spec asks for -- concept, product, Inventory item, lot, expiry and the Inventory transaction id --
/// so a recall can answer "which patients received this batch" from pharmacy data alone (§39).
///
/// A line has no quantity-on-hand of its own: <see cref="InventoryTransactionId"/> is the proof that
/// the stock actually moved, and it is null until Inventory says so.
/// </summary>
public sealed class DispenseLine : AuditableEntity
{
    public Guid DispenseId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>Denormalized from the product so a line resolves its stock item without a second hop.</summary>
    public Guid InventoryItemId { get; private set; }

    /// <summary>Quantity in dispensing units.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>
    /// The unit <see cref="Quantity"/> is expressed in -- the product's dispensing unit at the time
    /// of the dispense (HIS-071: every pharmacy quantity carries its unit id). Null only on lines
    /// written before units were recorded.
    /// </summary>
    public Guid? QuantityUnitOfMeasureId { get; private set; }

    /// <summary>
    /// The same quantity in the Inventory item's stock-keeping unit -- what the ledger row moved.
    /// 20 tablets of a 10-tablet box is 2 here. Null until the stock movement is computed.
    /// </summary>
    public decimal? StockQuantity { get; private set; }

    /// <summary>
    /// The <b>primary</b> lot: the first the policy ranked, and for a line filled from a single lot
    /// the only one. It is kept populated even when the line draws from several (HIS-106) so that
    /// every reader written before allocations existed still sees a real lot rather than a null.
    ///
    /// <para>
    /// <b>It is a snapshot, not the whole truth.</b> Anything asking "which lots did this line
    /// draw on" — recall exposure, cold-chain exposure, the controlled register, a returns credit —
    /// must read <see cref="Allocations"/>, because a multi-lot line's second and third lots appear
    /// nowhere else. <see cref="DrewFromSeveralLots"/> says which kind of line this is.
    /// </para>
    /// </summary>
    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    private readonly List<LotAllocation> _allocations = [];

    /// <summary>
    /// Every lot this line drew on, with each one's quantity and its own Inventory movement. One row
    /// for a single-lot line, so this is uniform and a reader never has to branch on the line's own
    /// columns to find the lots.
    /// </summary>
    public IReadOnlyCollection<LotAllocation> Allocations => _allocations.AsReadOnly();

    /// <summary>True when the quantity came from more than one lot, which is the case the readers of <see cref="StockLotId"/> alone get wrong.</summary>
    public bool DrewFromSeveralLots => _allocations.Count > 1;

    /// <summary>
    /// The Inventory movement that took this quantity off the shelf. Null while the dispense is a
    /// draft or its stock commit failed; a finalized line always has one (spec §8.1, §51).
    /// </summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>
    /// The idempotency key sent to Inventory. Stable per line, so a retried finalize reconciles to
    /// the movement already posted instead of issuing the stock twice (spec §51, §53.5).
    /// </summary>
    public string StockSourceKey { get; private set; } = null!;

    /// <summary>Set when the pharmacist chose a lot other than the FEFO suggestion (spec §10).</summary>
    public bool IsLotOverride { get; private set; }

    public Guid? LotOverrideReasonItemId { get; private set; }

    /// <summary>The pharmacist's own words on why the suggested lot was not used -- narrative, beside the coded reason (spec §10).</summary>
    public string? LotOverrideComment { get; private set; }

    /// <summary>
    /// The medication that was actually ordered, when this line dispensed a different one (spec §40:
    /// "preserve original ordered medication and dispensed/substituted medication relationship").
    /// Null on an ordinary line, where the ordered and dispensed medication are the same.
    /// </summary>
    public Guid? SubstitutedForMedicationConceptId { get; private set; }

    /// <summary>How the substitution relates to what was ordered -- generic, brand or a therapeutic swap.</summary>
    public MedicationAlternativeType? SubstitutionType { get; private set; }

    /// <summary>Why the substitution was made ("reason-medication-substitution" catalog).</summary>
    public Guid? SubstitutionReasonItemId { get; private set; }

    /// <summary>The prescriber who agreed to it, when the substitution needed their agreement.</summary>
    public Guid? SubstitutionApprovedByUserId { get; private set; }

    private DispenseLine()
    {
    }

    public static DispenseLine Create(
        Guid dispenseId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? stockLotId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        bool isLotOverride = false,
        Guid? lotOverrideReasonItemId = null,
        Guid? substitutedForMedicationConceptId = null,
        MedicationAlternativeType? substitutionType = null,
        Guid? substitutionReasonItemId = null,
        Guid? substitutionApprovedByUserId = null,
        string? lotOverrideComment = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An Inventory item is required.", nameof(inventoryItemId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));

        // A substitution has to say what it replaced, how, and why. Any one of the three missing turns
        // it into an unexplained change of medication (spec §40).
        if (substitutedForMedicationConceptId is not null
            && (substitutionType is null || substitutionReasonItemId is null))
        {
            throw new ArgumentException(
                "A substitution must record its type and a coded reason.", nameof(substitutionType));
        }

        // Departing from the suggested lot is a decision, and a decision has a coded reason (spec §10).
        if (isLotOverride && lotOverrideReasonItemId is null)
            throw new ArgumentException("A lot override must record a coded reason.", nameof(lotOverrideReasonItemId));

        if (substitutedForMedicationConceptId == medicationConceptId)
        {
            throw new ArgumentException(
                "A line is only a substitution when the dispensed medication differs from the ordered one.",
                nameof(substitutedForMedicationConceptId));
        }

        var line = new DispenseLine
        {
            DispenseId = dispenseId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            Quantity = quantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            IsLotOverride = isLotOverride,
            LotOverrideReasonItemId = lotOverrideReasonItemId,
            LotOverrideComment = string.IsNullOrWhiteSpace(lotOverrideComment) ? null : lotOverrideComment.Trim(),
            SubstitutedForMedicationConceptId = substitutedForMedicationConceptId,
            SubstitutionType = substitutionType,
            SubstitutionReasonItemId = substitutionReasonItemId,
            SubstitutionApprovedByUserId = substitutionApprovedByUserId,
        };

        // Derived from the line's own id so the key is stable across retries without the caller
        // having to invent and persist one.
        line.StockSourceKey = $"PHARM-DL-{line.Id:N}";

        return line;
    }

    /// <summary>
    /// Copies the lot's number and expiry onto the line after the stock movement, so the traceability
    /// kept here matches the lot Inventory actually drew from rather than what was requested (spec §10).
    /// </summary>
    public void StampLot(string lotNumber, DateOnly? expiryDate)
    {
        if (string.IsNullOrWhiteSpace(lotNumber))
            throw new ArgumentException("A lot number is required.", nameof(lotNumber));

        LotNumber = lotNumber.Trim();
        ExpiryDate = expiryDate;
    }

    /// <summary>Records the Inventory movement that fulfilled this line. Set once and never rewritten.</summary>
    /// <summary>
    /// Records the split the allocator produced. The first share is stamped onto the line's own
    /// columns as the primary lot, so a single-lot line looks exactly as it did before HIS-106 and a
    /// multi-lot one still answers "which lot" with a real answer rather than a null.
    /// </summary>
    public IReadOnlyList<LotAllocation> AllocateLots(IEnumerable<LotShare> shares)
    {
        if (_allocations.Count > 0)
            throw new InvalidOperationException("This line has already been allocated to lots.");

        var ordered = shares.OrderBy(s => s.Rank).ToList();

        if (ordered.Count == 0)
            throw new ArgumentException("An allocation with no shares is not an allocation.", nameof(shares));

        foreach (var share in ordered)
        {
            _allocations.Add(LotAllocation.Create(
                Id, share.StockLotId, share.Quantity, share.Rank, share.LotNumber, share.ExpiryDate));
        }

        var primary = ordered[0];
        StockLotId = primary.StockLotId;
        LotNumber = primary.LotNumber ?? LotNumber;
        ExpiryDate = primary.ExpiryDate ?? ExpiryDate;

        return _allocations.AsReadOnly();
    }

    public void AttachInventoryTransaction(Guid inventoryTransactionId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("An Inventory transaction id is required.", nameof(inventoryTransactionId));

        if (InventoryTransactionId is not null && InventoryTransactionId != inventoryTransactionId)
            throw new InvalidOperationException("This dispense line is already reconciled to a different Inventory transaction.");

        InventoryTransactionId = inventoryTransactionId;
    }

    /// <summary>
    /// Fixes the unit the quantity was counted in and what that comes to in stock units, before the
    /// Inventory issue is posted with the latter. Rewriting it after the stock moved would let the
    /// line and the ledger disagree, so it is set once.
    /// </summary>
    public void SetUnits(Guid? quantityUnitOfMeasureId, decimal stockQuantity)
    {
        if (stockQuantity <= 0)
            throw new ArgumentException("Stock quantity must be greater than zero.", nameof(stockQuantity));

        if (InventoryTransactionId is not null)
            throw new InvalidOperationException("The units of a line cannot change after its stock movement was posted.");

        QuantityUnitOfMeasureId = quantityUnitOfMeasureId;
        StockQuantity = stockQuantity;
    }

    /// <summary>True when this line dispensed something other than what was ordered.</summary>
    public bool IsSubstitution => SubstitutedForMedicationConceptId is not null;
}
