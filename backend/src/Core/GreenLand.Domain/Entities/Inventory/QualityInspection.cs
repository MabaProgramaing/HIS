using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>What inspection decided about one received batch (spec §6.8).</summary>
public enum QualityInspectionLineOutcome
{
    Accepted = 1,
    PartiallyAccepted = 2,
    Rejected = 3,
    Quarantined = 4,
}

/// <summary>Where rejected material goes (spec §6.8, §6.9).</summary>
public enum RejectedMaterialDisposition
{
    Pending = 1,
    SupplierReturn = 2,
    Disposal = 3,
    ReworkAndReinspect = 4,
}

public enum QualityInspectionStatus
{
    Draft = 1,
    Completed = 2,

    /// <summary>
    /// The receipt this inspection decided was voided, so the decision was undone: the stock it
    /// released was taken back out of every status it went into. The record is kept — what was
    /// inspected, by whom, with what outcome — because the decision was made; it just no longer
    /// applies to anything on the shelf.
    /// </summary>
    Reversed = 3,
}

/// <summary>
/// The quality decision on a goods receipt (spec §6.8). Receiving records what arrived; this
/// records whether it may be used. Stock stays in <see cref="StockStatus.PendingInspection"/> until
/// a line here accepts it — the "received is not available" rule — and rejected quantity moves to
/// <see cref="StockStatus.Rejected"/> rather than silently disappearing.
/// </summary>
public sealed class QualityInspection : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid GoodsReceiptId { get; private set; }

    /// <summary>
    /// Who inspected. Segregation of duties (spec §31.2) requires this to differ from the receipt's
    /// receiver; the command enforces that, since only it can see both records.
    /// </summary>
    public Guid InspectorUserId { get; private set; }

    public DateTimeOffset InspectedAt { get; private set; }

    public QualityInspectionStatus Status { get; private set; } = QualityInspectionStatus.Draft;

    public string? Notes { get; private set; }

    private readonly List<QualityInspectionLine> _lines = [];

    public IReadOnlyCollection<QualityInspectionLine> Lines => _lines.AsReadOnly();

    private QualityInspection()
    {
    }

    public static QualityInspection Create(
        Func<Guid, string> numberFactory,
        Guid goodsReceiptId,
        Guid inspectorUserId,
        DateTimeOffset inspectedAt,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (goodsReceiptId == Guid.Empty)
            throw new ArgumentException("Goods receipt is required.", nameof(goodsReceiptId));

        if (inspectorUserId == Guid.Empty)
            throw new ArgumentException("Inspector is required.", nameof(inspectorUserId));

        var inspection = new QualityInspection
        {
            GoodsReceiptId = goodsReceiptId,
            InspectorUserId = inspectorUserId,
            InspectedAt = inspectedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = QualityInspectionStatus.Draft,
        };

        var number = numberFactory(inspection.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Inspection number is required.", nameof(numberFactory));

        inspection.Number = number.Trim();

        return inspection;
    }

    /// <summary>
    /// Records the decision on one received batch. <paramref name="receivedQuantity"/> is what the
    /// receipt line booked; the accepted/rejected/damaged/missing split must add up to it, so a
    /// quantity cannot be quietly lost between receiving and inspection.
    /// </summary>
    public QualityInspectionLine AddLine(
        Guid goodsReceiptLineId,
        Guid itemId,
        decimal receivedQuantity,
        decimal acceptedQuantity,
        decimal rejectedQuantity,
        decimal damagedQuantity = 0m,
        decimal missingQuantity = 0m,
        decimal extraQuantity = 0m,
        bool specificationVariance = false,
        bool temperatureDeviation = false,
        RejectedMaterialDisposition disposition = RejectedMaterialDisposition.Pending,
        string? notes = null)
    {
        if (Status != QualityInspectionStatus.Draft)
            throw new InvalidOperationException("A completed inspection cannot take further lines.");

        if (_lines.Any(l => l.GoodsReceiptLineId == goodsReceiptLineId))
            throw new InvalidOperationException("This receipt line has already been inspected on this inspection.");

        var line = QualityInspectionLine.Create(
            goodsReceiptLineId, itemId, receivedQuantity, acceptedQuantity, rejectedQuantity,
            damagedQuantity, missingQuantity, extraQuantity, specificationVariance, temperatureDeviation,
            disposition, notes);

        _lines.Add(line);

        return line;
    }

    public decimal TotalAcceptedQuantity => _lines.Sum(l => l.AcceptedQuantity);

    public decimal TotalRejectedQuantity => _lines.Sum(l => l.RejectedQuantity);

    public decimal TotalQuarantinedQuantity =>
        _lines.Where(l => l.Outcome == QualityInspectionLineOutcome.Quarantined).Sum(l => l.RejectedQuantity);

    /// <summary>
    /// Finalises the inspection and raises the outcome events. The command posts the matching ledger
    /// status-moves; this only closes the record and announces what was decided, so the events
    /// dispatch in the same transaction as the stock movement they describe.
    /// <paramref name="purchaseOrderId"/> is passed in because an inspection is anchored to a receipt,
    /// not an order, but the ready-for-matching announcement is what procurement keys off.
    /// </summary>
    public void Complete(bool allReceiptLinesInspected, Guid purchaseOrderId)
    {
        if (Status == QualityInspectionStatus.Completed)
            throw new InvalidOperationException("This inspection has already been completed.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("An inspection needs at least one inspected line.");

        Status = QualityInspectionStatus.Completed;

        AddDomainEvent(new QualityInspectionCompletedDomainEvent(
            Id, Number, GoodsReceiptId, InspectorUserId, TotalAcceptedQuantity, TotalRejectedQuantity, allReceiptLinesInspected));

        if (TotalAcceptedQuantity > 0)
            AddDomainEvent(new QualityAcceptedDomainEvent(Id, Number, GoodsReceiptId, TotalAcceptedQuantity));

        if (TotalRejectedQuantity > 0)
            AddDomainEvent(new QualityRejectedDomainEvent(Id, Number, GoodsReceiptId, TotalRejectedQuantity));

        if (TotalQuarantinedQuantity > 0)
            AddDomainEvent(new StockQuarantinedDomainEvent(Id, Number, GoodsReceiptId, TotalQuarantinedQuantity));

        // Only a fully inspected receipt can be matched: the three-way match compares the invoice
        // against accepted quantity, which is not settled while batches are still awaiting a decision.
        if (allReceiptLinesInspected)
        {
            AddDomainEvent(new GoodsReceiptReadyForMatchingDomainEvent(
                GoodsReceiptId, Number, purchaseOrderId, TotalAcceptedQuantity));
        }
    }

    /// <summary>
    /// Undoes the decision because the receipt it was made on has been voided. Like
    /// <see cref="Complete"/>, this does not move stock — the void handler posts the reversing
    /// ledger legs, having first proved every unit is still on hand — it records that the outcome no
    /// longer applies and announces it, so anything downstream that acted on the acceptance (invoice
    /// matching, a supplier-return raised for the rejects) hears in the same transaction.
    /// </summary>
    public void Reverse(string voidedReceiptNumber)
    {
        if (Status == QualityInspectionStatus.Reversed)
            throw new InvalidOperationException("This inspection has already been reversed.");

        if (Status != QualityInspectionStatus.Completed)
            throw new InvalidOperationException("Only a completed inspection can be reversed.");

        Status = QualityInspectionStatus.Reversed;

        AddDomainEvent(new QualityInspectionReversedDomainEvent(
            Id, Number, GoodsReceiptId, voidedReceiptNumber, TotalAcceptedQuantity, TotalRejectedQuantity));
    }
}

/// <summary>One inspected batch (spec §6.8).</summary>
public sealed class QualityInspectionLine : AuditableEntity
{
    public Guid QualityInspectionId { get; private set; }

    public Guid GoodsReceiptLineId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>What the goods receipt booked for this batch, carried here so the split can be checked.</summary>
    public decimal ReceivedQuantity { get; private set; }

    public decimal AcceptedQuantity { get; private set; }

    public decimal RejectedQuantity { get; private set; }

    public decimal DamagedQuantity { get; private set; }

    public decimal MissingQuantity { get; private set; }

    /// <summary>Quantity found over and above what the receipt booked. Not released by this line.</summary>
    public decimal ExtraQuantity { get; private set; }

    public bool SpecificationVariance { get; private set; }

    public bool TemperatureDeviation { get; private set; }

    public QualityInspectionLineOutcome Outcome { get; private set; }

    public RejectedMaterialDisposition Disposition { get; private set; }

    public string? Notes { get; private set; }

    private QualityInspectionLine()
    {
    }

    internal static QualityInspectionLine Create(
        Guid goodsReceiptLineId,
        Guid itemId,
        decimal receivedQuantity,
        decimal acceptedQuantity,
        decimal rejectedQuantity,
        decimal damagedQuantity,
        decimal missingQuantity,
        decimal extraQuantity,
        bool specificationVariance,
        bool temperatureDeviation,
        RejectedMaterialDisposition disposition,
        string? notes)
    {
        if (goodsReceiptLineId == Guid.Empty)
            throw new ArgumentException("Goods receipt line is required.", nameof(goodsReceiptLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (receivedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(receivedQuantity), "Received quantity must be positive.");

        foreach (var (value, name) in new[]
                 {
                     (acceptedQuantity, nameof(acceptedQuantity)),
                     (rejectedQuantity, nameof(rejectedQuantity)),
                     (damagedQuantity, nameof(damagedQuantity)),
                     (missingQuantity, nameof(missingQuantity)),
                     (extraQuantity, nameof(extraQuantity)),
                 })
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(name, "Quantity cannot be negative.");
        }

        // Everything received has to be accounted for: accepted, rejected, or never actually there.
        if (acceptedQuantity + rejectedQuantity + missingQuantity != receivedQuantity)
        {
            throw new ArgumentException(
                "Accepted, rejected, and missing quantities must add up to the received quantity.", nameof(acceptedQuantity));
        }

        if (damagedQuantity > rejectedQuantity)
            throw new ArgumentException("Damaged quantity cannot exceed the rejected quantity.", nameof(damagedQuantity));

        if (rejectedQuantity == 0 && disposition != RejectedMaterialDisposition.Pending)
            throw new ArgumentException("A line with nothing rejected cannot carry a disposition.", nameof(disposition));

        var outcome = DetermineOutcome(acceptedQuantity, rejectedQuantity, disposition);

        return new QualityInspectionLine
        {
            GoodsReceiptLineId = goodsReceiptLineId,
            ItemId = itemId,
            ReceivedQuantity = receivedQuantity,
            AcceptedQuantity = acceptedQuantity,
            RejectedQuantity = rejectedQuantity,
            DamagedQuantity = damagedQuantity,
            MissingQuantity = missingQuantity,
            ExtraQuantity = extraQuantity,
            SpecificationVariance = specificationVariance,
            TemperatureDeviation = temperatureDeviation,
            Outcome = outcome,
            Disposition = disposition,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>
    /// Rejected material awaiting a decision is held in quarantine rather than written off — that is
    /// what <see cref="RejectedMaterialDisposition.Pending"/> and
    /// <see cref="RejectedMaterialDisposition.ReworkAndReinspect"/> mean physically, and it is the
    /// difference between stock that may yet come back and stock that will not.
    /// </summary>
    private static QualityInspectionLineOutcome DetermineOutcome(
        decimal acceptedQuantity, decimal rejectedQuantity, RejectedMaterialDisposition disposition)
    {
        if (rejectedQuantity == 0)
            return QualityInspectionLineOutcome.Accepted;

        if (disposition is RejectedMaterialDisposition.Pending or RejectedMaterialDisposition.ReworkAndReinspect)
            return QualityInspectionLineOutcome.Quarantined;

        return acceptedQuantity > 0
            ? QualityInspectionLineOutcome.PartiallyAccepted
            : QualityInspectionLineOutcome.Rejected;
    }

    /// <summary>The status this line's rejected quantity lands in once the ledger move is posted.</summary>
    public StockStatus RejectedIntoStatus =>
        Outcome == QualityInspectionLineOutcome.Quarantined ? StockStatus.Quarantine : StockStatus.Rejected;

    /// <summary>Records the disposition decided after the inspection was completed (spec §6.8).</summary>
    public void SetDisposition(RejectedMaterialDisposition disposition)
    {
        if (RejectedQuantity == 0)
            throw new InvalidOperationException("A line with nothing rejected has no disposition to set.");

        if (disposition == RejectedMaterialDisposition.Pending)
            throw new ArgumentException("Pending is the undecided state; choose where the rejected material goes.", nameof(disposition));

        Disposition = disposition;
    }
}
