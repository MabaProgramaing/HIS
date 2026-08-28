using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Where the stock is coming back from (spec §20.2).</summary>
public enum ReturnType
{
    DepartmentToWarehouse = 1,
    PatientUnused = 2,
    WarehouseToSupplier = 3,
    PharmacyReturn = 4,
    TransferCorrection = 5,
    Other = 6,
}

/// <summary>Physical state of the returned goods, which usually decides the disposition (spec §20.2).</summary>
public enum ReturnedCondition
{
    SealedUnopened = 1,
    OpenedUnused = 2,
    Damaged = 3,
    Expired = 4,
    TemperatureCompromised = 5,
    Contaminated = 6,
    Unknown = 7,
}

/// <summary>
/// What happens to the stock once it is back (spec §20.2). This is a separate decision from the
/// return itself: goods physically coming back does not mean they are usable again, and the whole
/// point of recording the two apart is that someone has to make that call deliberately.
/// </summary>
public enum ReturnDisposition
{
    ReturnToAvailable = 1,
    Quarantine = 2,
    Dispose = 3,
    /// <summary>Stays in whatever blocked status it already held — a recalled batch coming back stays recalled.</summary>
    RemainBlocked = 4,
}

public enum ReturnTransactionStatus
{
    Draft = 1,
    Posted = 2,
    Cancelled = 3,
}

/// <summary>
/// Stock coming back, whatever it is coming back from (spec §20.2, §34). One entity covers every
/// return type because the accounting is the same in each case: an explicit inbound ledger entry that
/// reverses the business effect **without erasing the original issue**. The original movement stays
/// exactly as it was posted — that is the difference between a correction and a cover-up, and it is
/// what lets an auditor see that stock went out and later came back rather than never having left.
/// </summary>
public sealed class ReturnTransaction : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public ReturnType ReturnType { get; private set; }

    /// <summary>The ledger entry being reversed, when the return traces back to one.</summary>
    public Guid? SourceTransactionId { get; private set; }

    /// <summary>The document the stock originally left on — a requisition, issue, or consumption record.</summary>
    public Guid? SourceDocumentId { get; private set; }

    public string? SourceDocumentReference { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public Guid? StockSerialId { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid UomId { get; private set; }

    public ReturnedCondition Condition { get; private set; }

    /// <summary>The warehouse the stock is coming back into.</summary>
    public Guid WarehouseId { get; private set; }

    public Guid? SourceLocationId { get; private set; }

    public Guid? DestinationLocationId { get; private set; }

    public Guid? ActorId { get; private set; }

    public DateTimeOffset ReturnedAt { get; private set; }

    public string Reason { get; private set; } = null!;

    public ReturnDisposition Disposition { get; private set; }

    public ReturnTransactionStatus Status { get; private set; } = ReturnTransactionStatus.Draft;

    public DateTimeOffset? PostedAt { get; private set; }

    /// <summary>The inbound ledger entry this return posted, once it has been posted.</summary>
    public Guid? PostedTransactionId { get; private set; }

    public string? EvidenceNote { get; private set; }

    private ReturnTransaction()
    {
    }

    public static ReturnTransaction Create(
        Func<Guid, string> numberFactory,
        ReturnType returnType,
        Guid itemId,
        decimal quantity,
        Guid uomId,
        Guid warehouseId,
        DateTimeOffset returnedAt,
        string reason,
        ReturnedCondition condition = ReturnedCondition.Unknown,
        ReturnDisposition? disposition = null,
        Guid? stockLotId = null,
        string? lotNumber = null,
        Guid? stockSerialId = null,
        Guid? sourceTransactionId = null,
        Guid? sourceDocumentId = null,
        string? sourceDocumentReference = null,
        Guid? sourceLocationId = null,
        Guid? destinationLocationId = null,
        Guid? actorId = null,
        string? evidenceNote = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be positive.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A return needs a reason.", nameof(reason));

        var resolvedDisposition = disposition ?? DefaultDispositionFor(condition);

        // Only sealed stock may go straight back to available. Anything opened, damaged, expired,
        // contaminated, or of unknown provenance has to be looked at first -- restocking it on a
        // caller's say-so is exactly the mistake this guard exists to prevent.
        if (resolvedDisposition == ReturnDisposition.ReturnToAvailable && condition != ReturnedCondition.SealedUnopened)
        {
            throw new ArgumentException(
                $"Stock returned as {condition} cannot go straight back to available; quarantine or dispose of it.",
                nameof(disposition));
        }

        var returnTransaction = new ReturnTransaction
        {
            ReturnType = returnType,
            ItemId = itemId,
            Quantity = quantity,
            UomId = uomId,
            WarehouseId = warehouseId,
            ReturnedAt = returnedAt,
            Reason = reason.Trim(),
            Condition = condition,
            Disposition = resolvedDisposition,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            StockSerialId = stockSerialId,
            SourceTransactionId = sourceTransactionId,
            SourceDocumentId = sourceDocumentId,
            SourceDocumentReference = string.IsNullOrWhiteSpace(sourceDocumentReference) ? null : sourceDocumentReference.Trim(),
            SourceLocationId = sourceLocationId,
            DestinationLocationId = destinationLocationId,
            ActorId = actorId,
            EvidenceNote = string.IsNullOrWhiteSpace(evidenceNote) ? null : evidenceNote.Trim(),
            Status = ReturnTransactionStatus.Draft,
        };

        var number = numberFactory(returnTransaction.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Return number is required.", nameof(numberFactory));

        returnTransaction.Number = number.Trim();

        return returnTransaction;
    }

    /// <summary>
    /// What a given condition implies when nobody says otherwise. Deliberately conservative: only
    /// sealed stock is presumed usable, because the cost of wrongly restocking a compromised item is
    /// far higher than the cost of quarantining a good one.
    /// </summary>
    public static ReturnDisposition DefaultDispositionFor(ReturnedCondition condition) =>
        condition switch
        {
            ReturnedCondition.SealedUnopened => ReturnDisposition.ReturnToAvailable,
            ReturnedCondition.Expired or ReturnedCondition.Contaminated => ReturnDisposition.Dispose,
            _ => ReturnDisposition.Quarantine,
        };

    /// <summary>The stock status the returned quantity lands in, given its disposition (spec §20.2).</summary>
    public StockStatus TargetStatus => Disposition switch
    {
        ReturnDisposition.ReturnToAvailable => StockStatus.Available,
        ReturnDisposition.Quarantine => StockStatus.Quarantine,
        ReturnDisposition.Dispose => StockStatus.Damaged,
        _ => StockStatus.RecallHold,
    };

    /// <summary>True when the return puts stock back where it can be used again.</summary>
    public bool RestoresAvailability => Disposition == ReturnDisposition.ReturnToAvailable;

    /// <summary>
    /// Records the return against the ledger. The caller posts the inbound entry and passes its id
    /// back, so the document and the movement reference each other.
    /// </summary>
    public void Post(Guid postedTransactionId, DateTimeOffset postedAt)
    {
        if (Status != ReturnTransactionStatus.Draft)
            throw new InvalidOperationException($"Cannot post a return in {Status} status.");

        Status = ReturnTransactionStatus.Posted;
        PostedTransactionId = postedTransactionId;
        PostedAt = postedAt;

        AddDomainEvent(new StockReturnedDomainEvent(
            Id, Number, ReturnType.ToString(), ItemId, StockLotId, Quantity, WarehouseId,
            Disposition.ToString(), TargetStatus.ToString()));
    }

    /// <summary>
    /// Cancels a return that was never posted. A posted return is not cancellable — the stock has
    /// physically moved, so undoing it means posting another movement, not deleting this record.
    /// </summary>
    public void Cancel()
    {
        if (Status != ReturnTransactionStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel a return in {Status} status.");

        Status = ReturnTransactionStatus.Cancelled;
    }
}
