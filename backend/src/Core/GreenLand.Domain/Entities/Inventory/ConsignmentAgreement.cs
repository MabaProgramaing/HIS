using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Who decides what gets replenished, which is the practical difference between the two arrangements
/// (spec §22). Under plain consignment the hospital orders and the supplier is paid on use; under
/// vendor-managed inventory the supplier also watches the levels and tops them up unasked.
/// </summary>
public enum ConsignmentModel
{
    Consignment = 1,
    VendorManagedInventory = 2,
}

public enum ConsignmentAgreementStatus
{
    Draft = 1,
    Active = 2,
    Suspended = 3,
    Expired = 4,
    Terminated = 5,
}

/// <summary>
/// A standing arrangement under which a supplier's stock sits on the hospital's shelves while
/// remaining the supplier's property until it is used (spec §22).
///
/// The whole point is that <b>possession and ownership come apart</b>. Consigned stock is on hand,
/// pickable, and counted like any other stock — but the hospital owes nothing for it until it is
/// consumed, at which point ownership transfers and a payable arises. Getting that wrong in either
/// direction is expensive: treat it as owned and the balance sheet carries inventory the hospital
/// does not own; treat it as absent and clinicians cannot find stock that is physically there.
///
/// Ownership is therefore <b>not</b> a stock status. Status answers "is this usable" — available,
/// quarantined, recall-held — and consigned stock has a status of its own independently. Ownership
/// rides on the <see cref="StockLot"/>, because a batch arrives whole under one agreement.
/// </summary>
public sealed class ConsignmentAgreement : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public ConsignmentModel Model { get; private set; }

    public ConsignmentAgreementStatus Status { get; private set; }

    /// <summary>The supplier's own contract reference, when they have one.</summary>
    public string? ExternalReference { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    /// <summary>
    /// Days after consumption within which the supplier may invoice. Kept because a consumption that
    /// nobody billed within the agreed window is a dispute, and the window has to be knowable.
    /// </summary>
    public int? SettlementDays { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public DateTimeOffset? TerminatedAt { get; private set; }

    public string? TerminationReason { get; private set; }

    private readonly List<ConsignmentAgreementLine> _lines = [];

    public IReadOnlyCollection<ConsignmentAgreementLine> Lines => _lines.AsReadOnly();

    private ConsignmentAgreement()
    {
    }

    public static ConsignmentAgreement Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
        Guid warehouseId,
        ConsignmentModel model,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        string? externalReference = null,
        int? settlementDays = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (effectiveTo is { } end && end < effectiveFrom)
            throw new ArgumentException("The agreement cannot end before it starts.", nameof(effectiveTo));

        if (settlementDays is < 0)
            throw new ArgumentOutOfRangeException(nameof(settlementDays), "Settlement days cannot be negative.");

        var agreement = new ConsignmentAgreement
        {
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Model = model,
            Status = ConsignmentAgreementStatus.Draft,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim(),
            SettlementDays = settlementDays,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        var number = numberFactory(agreement.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Agreement number is required.", nameof(numberFactory));
        agreement.Number = number.Trim();

        return agreement;
    }

    /// <summary>
    /// Adds an item to the agreement, with the price the supplier will invoice at on consumption and
    /// the stock levels the arrangement is meant to hold.
    /// </summary>
    public ConsignmentAgreementLine AddLine(
        Guid itemId,
        decimal unitPrice,
        string currencyCode,
        decimal? targetQuantity = null,
        decimal? reorderPoint = null)
    {
        if (Status is ConsignmentAgreementStatus.Terminated or ConsignmentAgreementStatus.Expired)
            throw new InvalidOperationException($"Cannot change the lines of an agreement in {Status} status.");

        if (_lines.Any(l => l.ItemId == itemId))
            throw new InvalidOperationException("That item is already on the agreement.");

        var line = ConsignmentAgreementLine.Create(Id, itemId, unitPrice, currencyCode, targetQuantity, reorderPoint);
        _lines.Add(line);
        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        if (Status is ConsignmentAgreementStatus.Terminated or ConsignmentAgreementStatus.Expired)
            throw new InvalidOperationException($"Cannot change the lines of an agreement in {Status} status.");

        _lines.RemoveAll(l => l.Id == lineId);
    }

    public void Activate(DateTimeOffset activatedAt)
    {
        if (Status is not (ConsignmentAgreementStatus.Draft or ConsignmentAgreementStatus.Suspended))
            throw new InvalidOperationException($"Cannot activate an agreement in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot activate an agreement with no items on it.");

        Status = ConsignmentAgreementStatus.Active;
        ActivatedAt ??= activatedAt;
    }

    /// <summary>
    /// Pauses the arrangement without ending it. Stock already on the shelf stays consigned — suspending
    /// stops new deliveries, it does not retroactively change who owns what is already there.
    /// </summary>
    public void Suspend()
    {
        if (Status != ConsignmentAgreementStatus.Active)
            throw new InvalidOperationException($"Cannot suspend an agreement in {Status} status.");

        Status = ConsignmentAgreementStatus.Suspended;
    }

    /// <summary>
    /// Ends the arrangement. Any consigned stock still on the shelf has to be settled or returned
    /// separately — terminating the paperwork does not make the supplier's goods disappear.
    /// </summary>
    public void Terminate(DateTimeOffset terminatedAt, string? reason)
    {
        if (Status is ConsignmentAgreementStatus.Terminated)
            throw new InvalidOperationException("The agreement is already terminated.");

        Status = ConsignmentAgreementStatus.Terminated;
        TerminatedAt = terminatedAt;
        TerminationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>True when the agreement can take new consigned deliveries on the given date.</summary>
    public bool AcceptsDeliveriesOn(DateOnly date) =>
        Status == ConsignmentAgreementStatus.Active
        && date >= EffectiveFrom
        && (EffectiveTo is null || date <= EffectiveTo);
}

/// <summary>One item under a consignment agreement, with the price consumption will be billed at.</summary>
public sealed class ConsignmentAgreementLine : AuditableEntity
{
    public Guid ConsignmentAgreementId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>What the supplier invoices per unit once it is used. Frozen onto each consumption.</summary>
    public decimal UnitPrice { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    /// <summary>The level the arrangement aims to keep on the shelf; drives VMI replenishment advice.</summary>
    public decimal? TargetQuantity { get; private set; }

    public decimal? ReorderPoint { get; private set; }

    private ConsignmentAgreementLine()
    {
    }

    internal static ConsignmentAgreementLine Create(
        Guid agreementId, Guid itemId, decimal unitPrice, string currencyCode,
        decimal? targetQuantity, decimal? reorderPoint)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price cannot be negative.");

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency is required.", nameof(currencyCode));

        if (targetQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(targetQuantity), "Target quantity cannot be negative.");

        if (reorderPoint is < 0)
            throw new ArgumentOutOfRangeException(nameof(reorderPoint), "Reorder point cannot be negative.");

        return new ConsignmentAgreementLine
        {
            ConsignmentAgreementId = agreementId,
            ItemId = itemId,
            UnitPrice = unitPrice,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            TargetQuantity = targetQuantity,
            ReorderPoint = reorderPoint,
        };
    }

    public void UpdatePricing(decimal unitPrice, string currencyCode)
    {
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price cannot be negative.");

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency is required.", nameof(currencyCode));

        UnitPrice = unitPrice;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
    }

    public void UpdateLevels(decimal? targetQuantity, decimal? reorderPoint)
    {
        if (targetQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(targetQuantity), "Target quantity cannot be negative.");

        if (reorderPoint is < 0)
            throw new ArgumentOutOfRangeException(nameof(reorderPoint), "Reorder point cannot be negative.");

        TargetQuantity = targetQuantity;
        ReorderPoint = reorderPoint;
    }
}

public enum ConsumedConsignmentStatus
{
    /// <summary>Ownership has transferred and the supplier may invoice; nobody has yet.</summary>
    PendingSettlement = 1,
    Invoiced = 2,
    Settled = 3,
    Disputed = 4,
}

/// <summary>
/// The moment consigned stock became the hospital's problem (spec §22). Created when consigned stock
/// is consumed: ownership transfers, and this row is the liability that arises with it.
///
/// It is deliberately a separate record rather than a flag on the ledger entry. The ledger says stock
/// left the shelf; this says the hospital now owes for it, at a price frozen from the agreement at the
/// moment of use — because agreement prices change, and re-deriving the price later would silently
/// re-bill history.
/// </summary>
public sealed class ConsignmentConsumption : AuditableEntity
{
    public Guid ConsignmentAgreementId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    public decimal TotalValue => Quantity * UnitPrice;

    /// <summary>The ledger entry that took the stock off the shelf.</summary>
    public Guid? SourceTransactionId { get; private set; }

    public ConsumedConsignmentStatus Status { get; private set; }

    public DateTimeOffset ConsumedAt { get; private set; }

    public string? SupplierInvoiceReference { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    public string? DisputeReason { get; private set; }

    private ConsignmentConsumption()
    {
    }

    public static ConsignmentConsumption Create(
        Guid consignmentAgreementId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitPrice,
        string currencyCode,
        DateTimeOffset consumedAt,
        Guid? stockLotId = null,
        string? lotNumber = null,
        Guid? sourceTransactionId = null)
    {
        if (consignmentAgreementId == Guid.Empty)
            throw new ArgumentException("Agreement is required.", nameof(consignmentAgreementId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Consumed quantity must be positive.");

        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price cannot be negative.");

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency is required.", nameof(currencyCode));

        var consumption = new ConsignmentConsumption
        {
            ConsignmentAgreementId = consignmentAgreementId,
            ItemId = itemId,
            WarehouseId = warehouseId,
            Quantity = quantity,
            UnitPrice = unitPrice,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            ConsumedAt = consumedAt,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            SourceTransactionId = sourceTransactionId,
            Status = ConsumedConsignmentStatus.PendingSettlement,
        };

        consumption.AddDomainEvent(new ConsignmentStockConsumedDomainEvent(
            consumption.Id, consignmentAgreementId, itemId, warehouseId, stockLotId,
            quantity, unitPrice, consumption.CurrencyCode, consumedAt));

        return consumption;
    }

    public void MarkInvoiced(string supplierInvoiceReference)
    {
        if (Status is not (ConsumedConsignmentStatus.PendingSettlement or ConsumedConsignmentStatus.Disputed))
            throw new InvalidOperationException($"Cannot invoice a consumption in {Status} status.");

        if (string.IsNullOrWhiteSpace(supplierInvoiceReference))
            throw new ArgumentException("An invoice reference is required.", nameof(supplierInvoiceReference));

        Status = ConsumedConsignmentStatus.Invoiced;
        SupplierInvoiceReference = supplierInvoiceReference.Trim();
        DisputeReason = null;
    }

    public void MarkSettled(DateTimeOffset settledAt)
    {
        if (Status != ConsumedConsignmentStatus.Invoiced)
            throw new InvalidOperationException($"Cannot settle a consumption in {Status} status; it has to be invoiced first.");

        Status = ConsumedConsignmentStatus.Settled;
        SettledAt = settledAt;
    }

    /// <summary>
    /// Flags a billing disagreement. Note this does <b>not</b> reverse the stock movement — the goods
    /// were used regardless of who is right about the price.
    /// </summary>
    public void Dispute(string reason)
    {
        if (Status == ConsumedConsignmentStatus.Settled)
            throw new InvalidOperationException("A settled consumption cannot be disputed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A dispute needs a reason.", nameof(reason));

        Status = ConsumedConsignmentStatus.Disputed;
        DisputeReason = reason.Trim();
    }
}
