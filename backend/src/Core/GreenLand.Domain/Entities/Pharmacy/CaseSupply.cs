using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Where a case supply record has got to (spec §14; HIS-126).</summary>
public enum CaseSupplyStatus
{
    /// <summary>Medicines are being issued to the theatre. Nothing has been counted back.</summary>
    Open = 1,

    /// <summary>Counted back and every line balances or its variance has been explained.</summary>
    Reconciled = 2,

    /// <summary>Closed. The controlled lines have reached the register and nothing more can change.</summary>
    Closed = 3,

    /// <summary>Abandoned — the case did not happen. Kept, never deleted.</summary>
    Cancelled = 4,
}

/// <summary>
/// What a theatre was given for one surgical case, and what came back (spec §14; HIS-126).
///
/// <para>
/// <b>This is deliberately a second record of the same event, and it must stay that way.</b>
/// <c>AnaesthesiaRecord</c>'s timeline already answers "what was given and when" — that is the
/// clinical narrative and it belongs to the anaesthetist. But <c>AnaesthesiaEvent.Dose</c> is a
/// <b>string</b>, so it cannot be summed; a variance report built by parsing free text would be
/// confidently wrong, and this one ends in a controlled-drug register. So the counts here are
/// entered by the people doing the count, and the anaesthetic chart is left alone.
/// </para>
///
/// <para>
/// Where the two can be compared without arithmetic, they are: a <c>MedicationGiven</c> event for a
/// product with no issued line is a presence check, not a sum, and it is worth surfacing.
/// </para>
///
/// <para>
/// It hangs off <c>SurgeryCase</c>; there is no pharmacy-side case entity, because the theatre list
/// already has one and two would disagree about when a case started.
/// </para>
/// </summary>
public sealed class CaseSupply : AuditableEntity
{
    private readonly List<CaseSupplyLine> _lines = [];

    public Guid SurgeryCaseId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public CaseSupplyStatus Status { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public Guid OpenedByUserId { get; private set; }

    public DateTimeOffset? ReconciledAt { get; private set; }

    public Guid? ReconciledByUserId { get; private set; }

    /// <summary>
    /// The anaesthetist who counted the controlled lines back, and the second person who watched.
    /// Required only when the case carried a controlled medicine — the same two-signature rule
    /// HIS-090 uses for every other controlled count.
    /// </summary>
    public Guid? CountedByUserId { get; private set; }

    public Guid? WitnessUserId { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public Guid? ClosedByUserId { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<CaseSupplyLine> Lines => _lines.AsReadOnly();

    public bool IsOpen => Status is CaseSupplyStatus.Open;

    public bool HasControlledLine => _lines.Exists(l => l.IsControlled);

    /// <summary>Lines whose numbers do not add up and which nobody has explained yet.</summary>
    public IReadOnlyList<CaseSupplyLine> UnexplainedVariances =>
        _lines.Where(l => l.HasVariance && !l.IsVarianceExplained).ToList();

    private CaseSupply()
    {
    }

    public static CaseSupply Open(
        Guid surgeryCaseId,
        Guid pharmacyLocationId,
        DateTimeOffset openedAt,
        Guid openedByUserId,
        string? notes = null)
    {
        if (surgeryCaseId == Guid.Empty)
            throw new ArgumentException("A case supply record belongs to a surgical case.", nameof(surgeryCaseId));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A supplying pharmacy is required.", nameof(pharmacyLocationId));

        if (openedByUserId == Guid.Empty)
            throw new ArgumentException("An opening user is required.", nameof(openedByUserId));

        return new CaseSupply
        {
            SurgeryCaseId = surgeryCaseId,
            PharmacyLocationId = pharmacyLocationId,
            Status = CaseSupplyStatus.Open,
            OpenedAt = openedAt,
            OpenedByUserId = openedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public CaseSupplyLine Issue(
        Guid medicationProductId,
        Guid medicationConceptId,
        Guid inventoryItemId,
        decimal quantity,
        bool isControlled,
        Guid? stockLotId = null,
        string? lotNumber = null)
    {
        if (Status is not CaseSupplyStatus.Open)
            throw new InvalidOperationException($"Nothing can be issued to a '{Status}' case supply record.");

        var existing = _lines.Find(l => l.MedicationProductId == medicationProductId && l.StockLotId == stockLotId);

        if (existing is not null)
        {
            // A second trip to the theatre for the same product and lot is more of the same line,
            // not a second line: the count at the end is per product, and two lines would make the
            // anaesthetist count the same vial twice.
            existing.AddIssued(quantity);

            return existing;
        }

        var line = CaseSupplyLine.Create(
            Id, medicationProductId, medicationConceptId, inventoryItemId, quantity, isControlled, stockLotId, lotNumber);

        _lines.Add(line);

        return line;
    }

    /// <summary>
    /// Records the count back and reconciles (spec §14).
    ///
    /// <para>
    /// A controlled line makes the two signatures mandatory, and the witness can never be the
    /// person counting — the same rule as every other controlled count (HIS-090).
    /// </para>
    /// </summary>
    public void Reconcile(DateTimeOffset at, Guid reconciledByUserId, Guid? countedByUserId, Guid? witnessUserId)
    {
        if (Status is not CaseSupplyStatus.Open)
            throw new InvalidOperationException($"A '{Status}' case supply record cannot be reconciled again.");

        if (reconciledByUserId == Guid.Empty)
            throw new ArgumentException("A reconciling user is required.", nameof(reconciledByUserId));

        if (HasControlledLine)
        {
            if (countedByUserId is null)
                throw new ArgumentException("A controlled medicine is counted by a named person.", nameof(countedByUserId));

            if (witnessUserId is null)
                throw new ArgumentException("A controlled count needs a witness.", nameof(witnessUserId));

            if (countedByUserId == witnessUserId)
            {
                throw new ArgumentException(
                    "A witness must be someone other than the person counting.", nameof(witnessUserId));
            }
        }

        Status = CaseSupplyStatus.Reconciled;
        ReconciledAt = at;
        ReconciledByUserId = reconciledByUserId;
        CountedByUserId = countedByUserId;
        WitnessUserId = witnessUserId;
    }

    /// <summary>
    /// Closes the record.
    ///
    /// <para>
    /// <b>Refuses while any variance is unexplained.</b> A case that closes with medicine
    /// unaccounted for is the exact failure §14 exists to prevent, and for a controlled line it is
    /// the failure a register exists to prevent.
    /// </para>
    /// </summary>
    public void Close(DateTimeOffset at, Guid closedByUserId)
    {
        if (Status is not CaseSupplyStatus.Reconciled)
            throw new InvalidOperationException($"A '{Status}' case supply record cannot be closed; reconcile it first.");

        if (closedByUserId == Guid.Empty)
            throw new ArgumentException("A closing user is required.", nameof(closedByUserId));

        if (UnexplainedVariances.Count > 0)
        {
            throw new InvalidOperationException(
                $"{UnexplainedVariances.Count} line(s) do not add up and nobody has explained why. A case cannot close with medicine unaccounted for.");
        }

        Status = CaseSupplyStatus.Closed;
        ClosedAt = at;
        ClosedByUserId = closedByUserId;
    }

    public void Cancel()
    {
        if (Status is CaseSupplyStatus.Closed)
            throw new InvalidOperationException("A closed case supply record cannot be cancelled.");

        Status = CaseSupplyStatus.Cancelled;
    }
}

/// <summary>
/// One medicine issued to a case, and what became of it (spec §14; HIS-126).
///
/// <para>
/// The four quantities are counted, not derived: issued, used, wasted, returned. A variance is
/// what is left over — and it is <b>reported rather than corrected</b>, because the arithmetic not
/// balancing is the finding.
/// </para>
/// </summary>
public sealed class CaseSupplyLine : AuditableEntity
{
    public Guid CaseSupplyId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    /// <summary>Copied at issue: whether it was controlled <i>then</i> is what governs this record.</summary>
    public bool IsControlled { get; private set; }

    public decimal IssuedQuantity { get; private set; }

    public decimal UsedQuantity { get; private set; }

    public decimal WastedQuantity { get; private set; }

    public decimal ReturnedQuantity { get; private set; }

    /// <summary>Why the numbers do not add up. Required before the case can close.</summary>
    public string? VarianceReason { get; private set; }

    public Guid? VarianceReasonItemId { get; private set; }

    /// <summary>The register entry a controlled line produced at close.</summary>
    public Guid? ControlledRegisterEntryId { get; private set; }

    /// <summary>
    /// Issued less everything accounted for. Positive means medicine is missing; negative means more
    /// was accounted for than went out, which is equally a discrepancy and equally worth an answer.
    /// </summary>
    public decimal Variance => IssuedQuantity - (UsedQuantity + WastedQuantity + ReturnedQuantity);

    public bool HasVariance => Variance != 0m;

    public bool IsVarianceExplained => VarianceReason is not null || VarianceReasonItemId is not null;

    private CaseSupplyLine()
    {
    }

    internal static CaseSupplyLine Create(
        Guid caseSupplyId,
        Guid medicationProductId,
        Guid medicationConceptId,
        Guid inventoryItemId,
        decimal quantity,
        bool isControlled,
        Guid? stockLotId,
        string? lotNumber)
    {
        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An inventory item is required.", nameof(inventoryItemId));

        if (quantity <= 0)
            throw new ArgumentException("An issued quantity is positive.", nameof(quantity));

        return new CaseSupplyLine
        {
            CaseSupplyId = caseSupplyId,
            MedicationProductId = medicationProductId,
            MedicationConceptId = medicationConceptId,
            InventoryItemId = inventoryItemId,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            IsControlled = isControlled,
            IssuedQuantity = quantity,
        };
    }

    internal void AddIssued(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentException("An issued quantity is positive.", nameof(quantity));

        IssuedQuantity += quantity;
    }

    /// <summary>
    /// Records what became of the medicine. Every figure is what somebody counted, and none of them
    /// is inferred from the others — an inferred number would make the variance always zero, which
    /// is the one thing this record must never do.
    /// </summary>
    public void Account(decimal used, decimal wasted, decimal returned)
    {
        if (used < 0 || wasted < 0 || returned < 0)
            throw new ArgumentException("A counted quantity cannot be negative.", nameof(used));

        UsedQuantity = used;
        WastedQuantity = wasted;
        ReturnedQuantity = returned;
    }

    /// <summary>Explains a variance. Only meaningful where there is one.</summary>
    public void ExplainVariance(string? reason, Guid? reasonItemId)
    {
        if (!HasVariance)
            throw new InvalidOperationException("This line balances; there is nothing to explain.");

        if (string.IsNullOrWhiteSpace(reason) && reasonItemId is null)
            throw new ArgumentException("A variance is explained with a reason.", nameof(reason));

        VarianceReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        VarianceReasonItemId = reasonItemId;
    }

    public void AttachRegisterEntry(Guid registerEntryId) => ControlledRegisterEntryId = registerEntryId;
}
