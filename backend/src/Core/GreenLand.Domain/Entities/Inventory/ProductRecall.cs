using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Who initiated the recall. Determines the reporting obligation, not the urgency.</summary>
public enum RecallSource
{
    Manufacturer = 1,
    Supplier = 2,
    RegulatoryAuthority = 3,
    Internal = 4,
}

/// <summary>
/// How far the recall reaches (the standard pharmaceutical classification). Class I means a
/// reasonable probability of serious harm or death; Class III means unlikely to cause harm. The
/// classification drives how hard the hospital has to chase the patients who already received it.
/// </summary>
public enum RecallClassification
{
    ClassI = 1,
    ClassII = 2,
    ClassIII = 3,
}

public enum ProductRecallStatus
{
    Draft = 1,
    Active = 2,
    Closed = 3,
    Cancelled = 4,
}

/// <summary>
/// A recall of a specific batch (spec §21.3, §29).
///
/// A recall does two things at once, and they are easy to conflate. It <b>blocks the stock that is
/// still on the shelf</b>, and it <b>identifies the patients who already received the batch</b>. Only
/// the first is a stock movement; the second is a trace query answered against the consumption
/// records, and no amount of stock blocking helps a patient who was dosed last week. The aggregate
/// keeps them separate: <see cref="RecordAffectedLot"/> tracks what was blocked, and the trace chain
/// (spec §12.3) answers who was reached.
///
/// Blocking is deliberately reversible — <see cref="ProductRecallStatus.Cancelled"/> and lot release
/// exist because manufacturers do withdraw recalls, and the stock was never destroyed, only held.
/// Destroying recalled stock is a <see cref="DisposalRequest"/>, with its own approval.
/// </summary>
public sealed class ProductRecall : AuditableEntity
{
    public string Number { get; private set; } = null!;

    /// <summary>The manufacturer's or authority's own recall reference, when they issued one.</summary>
    public string? ExternalReference { get; private set; }

    public Guid ItemId { get; private set; }

    public RecallSource Source { get; private set; }

    public RecallClassification Classification { get; private set; }

    public ProductRecallStatus Status { get; private set; }

    public string Reason { get; private set; } = null!;

    /// <summary>Free narrative from the issuing party — genuinely a notice, not structured data.</summary>
    public string? NoticeText { get; private set; }

    public Guid? SupplierId { get; private set; }

    public Guid? ManufacturerId { get; private set; }

    public DateTimeOffset AnnouncedAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public Guid? ActivatedByUserId { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public Guid? ClosedByUserId { get; private set; }

    public string? ClosureNote { get; private set; }

    private readonly List<ProductRecallLot> _lots = [];

    public IReadOnlyCollection<ProductRecallLot> Lots => _lots.AsReadOnly();

    /// <summary>Total quantity pulled off the shelf across every affected lot.</summary>
    public decimal TotalQuantityBlocked => _lots.Sum(l => l.QuantityBlocked);

    private ProductRecall()
    {
    }

    public static ProductRecall Create(
        Func<Guid, string> numberFactory,
        Guid itemId,
        RecallSource source,
        RecallClassification classification,
        string reason,
        DateTimeOffset announcedAt,
        string? externalReference = null,
        string? noticeText = null,
        Guid? supplierId = null,
        Guid? manufacturerId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A recall needs a reason.", nameof(reason));

        var recall = new ProductRecall
        {
            ItemId = itemId,
            Source = source,
            Classification = classification,
            Status = ProductRecallStatus.Draft,
            Reason = reason.Trim(),
            AnnouncedAt = announcedAt,
            ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim(),
            NoticeText = string.IsNullOrWhiteSpace(noticeText) ? null : noticeText.Trim(),
            SupplierId = supplierId,
            ManufacturerId = manufacturerId,
        };

        var number = numberFactory(recall.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Recall number is required.", nameof(numberFactory));
        recall.Number = number.Trim();

        return recall;
    }

    /// <summary>
    /// Activates the recall — the point at which the affected batches stop being issuable. Raises the
    /// event that the blocking handler acts on.
    /// </summary>
    public void Activate(Guid? activatedByUserId, DateTimeOffset activatedAt)
    {
        if (Status != ProductRecallStatus.Draft)
            throw new InvalidOperationException($"Cannot activate a recall in {Status} status.");

        Status = ProductRecallStatus.Active;
        ActivatedByUserId = activatedByUserId;
        ActivatedAt = activatedAt;

        AddDomainEvent(new ProductRecallActivatedDomainEvent(
            Id, Number, ItemId, Source.ToString(), Classification.ToString(), Reason, activatedAt));
    }

    /// <summary>
    /// Records that one lot was found and blocked, with how much was still on the shelf. Called once
    /// per affected lot as the activation sweep works through the warehouses.
    /// </summary>
    public ProductRecallLot RecordAffectedLot(Guid stockLotId, string? lotNumber, decimal quantityBlocked)
    {
        if (Status != ProductRecallStatus.Active)
            throw new InvalidOperationException($"Cannot record affected lots on a recall in {Status} status.");

        if (stockLotId == Guid.Empty)
            throw new ArgumentException("Stock lot is required.", nameof(stockLotId));

        if (quantityBlocked < 0)
            throw new ArgumentOutOfRangeException(nameof(quantityBlocked), "Blocked quantity cannot be negative.");

        var existing = _lots.FirstOrDefault(l => l.StockLotId == stockLotId);
        if (existing is not null)
            return existing;

        var lot = ProductRecallLot.Create(Id, stockLotId, lotNumber, quantityBlocked);
        _lots.Add(lot);
        return lot;
    }

    /// <summary>
    /// Closes the recall once every affected unit has been accounted for — returned, destroyed, or
    /// released. The note carries what was actually done, since that is what the follow-up audit asks.
    /// </summary>
    public void Close(Guid? closedByUserId, DateTimeOffset closedAt, string? closureNote)
    {
        if (Status != ProductRecallStatus.Active)
            throw new InvalidOperationException($"Cannot close a recall in {Status} status.");

        Status = ProductRecallStatus.Closed;
        ClosedByUserId = closedByUserId;
        ClosedAt = closedAt;
        ClosureNote = string.IsNullOrWhiteSpace(closureNote) ? null : closureNote.Trim();

        AddDomainEvent(new ProductRecallClosedDomainEvent(Id, Number, ItemId, TotalQuantityBlocked, closedAt));
    }

    /// <summary>
    /// Withdraws the recall and releases the blocked stock. Manufacturers do retract recalls, and the
    /// stock was only ever held, never destroyed — so this has to be possible without a workaround.
    /// </summary>
    public void Cancel()
    {
        if (Status is ProductRecallStatus.Closed or ProductRecallStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a recall in {Status} status.");

        var wasActive = Status == ProductRecallStatus.Active;
        Status = ProductRecallStatus.Cancelled;

        if (wasActive)
            AddDomainEvent(new ProductRecallCancelledDomainEvent(Id, Number, ItemId));
    }
}

/// <summary>One batch caught by a recall, and how much of it was still on the shelf when it hit.</summary>
public sealed class ProductRecallLot : AuditableEntity
{
    public Guid ProductRecallId { get; private set; }

    public Guid StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    /// <summary>Quantity moved to RecallHold at activation. Zero means the batch was already all issued.</summary>
    public decimal QuantityBlocked { get; private set; }

    /// <summary>
    /// What pharmacy actually moved into quarantine when the recall was activated (spec §39; HIS-096).
    ///
    /// Separate from <see cref="QuantityBlocked"/> because they answer different questions: the
    /// blocked figure is what the recall says must not be used, and this is what was found and
    /// physically taken off the shelf. A recall that closes without them being reconciled has not
    /// been reconciled.
    /// </summary>
    public decimal QuantityQuarantined { get; private set; }

    /// <summary>The ledger movement that quarantined it, so the claim can be traced to stock.</summary>
    public Guid? QuarantineTransactionId { get; private set; }

    public DateTimeOffset? QuarantinedAt { get; private set; }

    private ProductRecallLot()
    {
    }

    /// <summary>Records what came off the shelf. Additive: a second sweep finds what the first missed.</summary>
    public void RecordQuarantine(decimal quantity, Guid? transactionId, DateTimeOffset at)
    {
        if (quantity < 0)
            throw new ArgumentException("A quarantined quantity cannot be negative.", nameof(quantity));

        QuantityQuarantined += quantity;
        QuarantineTransactionId = transactionId ?? QuarantineTransactionId;
        QuarantinedAt = at;
    }

    internal static ProductRecallLot Create(Guid productRecallId, Guid stockLotId, string? lotNumber, decimal quantityBlocked) =>
        new()
        {
            ProductRecallId = productRecallId,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            QuantityBlocked = quantityBlocked,
        };
}
