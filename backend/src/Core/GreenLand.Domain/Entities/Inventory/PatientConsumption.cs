using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Which clinical system reported the consumption (spec §12.2, §13.2).</summary>
public enum ConsumptionSource
{
    Emr = 1,
    Pharmacy = 2,
    OperatingRoom = 3,
    Laboratory = 4,
    /// <summary>Recorded by hand in the inventory module rather than received from a clinical system.</summary>
    Manual = 5,
}

public enum PatientConsumptionStatus
{
    Recorded = 1,
    Reversed = 2,
}

/// <summary>
/// A record that stock was used on a patient (spec §12.2). This is the link between the ledger and
/// the clinical record, and it is deliberately thin: it stores <em>identifiers only</em> for the
/// patient, encounter, admission, procedure and provider, never names, diagnoses, or any other
/// clinical content (spec §12.2, §41). Inventory has no business holding that data, and a module
/// that accumulated it would become a second, unguarded patient record.
///
/// The lot or serial is captured because that is the whole point: when a batch is recalled, this is
/// the record that answers which patients received it.
/// </summary>
public sealed class PatientConsumption : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public Guid? StockSerialId { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid UomId { get; private set; }

    public Guid SourceWarehouseId { get; private set; }

    /// <summary>The ledger entry this consumption posted, so the movement and the clinical record agree.</summary>
    public Guid? IssueTransactionId { get; private set; }

    public DateTimeOffset ConsumedAt { get; private set; }

    /// <summary>Who confirmed the use — a clinician identifier from the source system, not an inventory user.</summary>
    public Guid? ConfirmedByActorId { get; private set; }

    public ConsumptionSource Source { get; private set; }

    // ---- Clinical links: identifiers only (spec §12.2, §41) --------------------------------------

    public Guid? PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? AdmissionId { get; private set; }

    public Guid? ProcedureId { get; private set; }

    public Guid? DepartmentId { get; private set; }

    public Guid? OrderingProviderId { get; private set; }

    public string? CostCenterReference { get; private set; }

    // ----------------------------------------------------------------------------------------------

    public PatientConsumptionStatus Status { get; private set; } = PatientConsumptionStatus.Recorded;

    /// <summary>Set when this consumption was reversed, pointing at the return that undid it.</summary>
    public Guid? ReturnLinkageId { get; private set; }

    public string? ReversalReason { get; private set; }

    public DateTimeOffset? ReversedAt { get; private set; }

    /// <summary>Carried from the inbound message so the whole chain can be traced across modules (spec §4).</summary>
    public string? CorrelationId { get; private set; }

    private PatientConsumption()
    {
    }

    public static PatientConsumption Create(
        Guid itemId,
        decimal quantity,
        Guid uomId,
        Guid sourceWarehouseId,
        DateTimeOffset consumedAt,
        ConsumptionSource source,
        Guid? stockLotId = null,
        string? lotNumber = null,
        Guid? stockSerialId = null,
        Guid? issueTransactionId = null,
        Guid? confirmedByActorId = null,
        Guid? patientId = null,
        Guid? encounterId = null,
        Guid? admissionId = null,
        Guid? procedureId = null,
        Guid? departmentId = null,
        Guid? orderingProviderId = null,
        string? costCenterReference = null,
        string? correlationId = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (sourceWarehouseId == Guid.Empty)
            throw new ArgumentException("Source warehouse is required.", nameof(sourceWarehouseId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Consumed quantity must be positive.");

        var consumption = new PatientConsumption
        {
            ItemId = itemId,
            Quantity = quantity,
            UomId = uomId,
            SourceWarehouseId = sourceWarehouseId,
            ConsumedAt = consumedAt,
            Source = source,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            StockSerialId = stockSerialId,
            IssueTransactionId = issueTransactionId,
            ConfirmedByActorId = confirmedByActorId,
            PatientId = patientId,
            EncounterId = encounterId,
            AdmissionId = admissionId,
            ProcedureId = procedureId,
            DepartmentId = departmentId,
            OrderingProviderId = orderingProviderId,
            CostCenterReference = string.IsNullOrWhiteSpace(costCenterReference) ? null : costCenterReference.Trim(),
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId.Trim(),
            Status = PatientConsumptionStatus.Recorded,
        };

        consumption.AddDomainEvent(new PatientItemConsumedDomainEvent(
            consumption.Id, itemId, stockLotId, quantity, sourceWarehouseId, patientId, procedureId, source.ToString()));

        return consumption;
    }

    /// <summary>Links the ledger entry once the handler has posted it.</summary>
    public void AttachIssueTransaction(Guid issueTransactionId) => IssueTransactionId = issueTransactionId;

    /// <summary>
    /// Reverses the consumption (spec §12.2). Whether the stock actually returns to available is the
    /// caller's decision, not this record's: an opened vial cannot go back on the shelf even though
    /// the paperwork reverses cleanly, so the handler posts the return leg only when the item is
    /// eligible, and <paramref name="returnedToStock"/> records which happened.
    /// </summary>
    public void Reverse(string reason, DateTimeOffset reversedAt, bool returnedToStock, Guid? returnLinkageId = null)
    {
        if (Status == PatientConsumptionStatus.Reversed)
            throw new InvalidOperationException("This consumption has already been reversed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reversing a consumption requires a reason.", nameof(reason));

        Status = PatientConsumptionStatus.Reversed;
        ReversalReason = reason.Trim();
        ReversedAt = reversedAt;
        ReturnLinkageId = returnLinkageId;

        AddDomainEvent(new PatientItemConsumptionReversedDomainEvent(
            Id, ItemId, StockLotId, Quantity, SourceWarehouseId, PatientId, returnedToStock, ReversalReason));

        if (returnedToStock)
        {
            AddDomainEvent(new UnusedItemReturnedDomainEvent(
                Id, ItemId, StockLotId, Quantity, SourceWarehouseId, PatientId, ProcedureId));
        }
    }
}
