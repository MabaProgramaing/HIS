using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Spec §16, §112, §187: a sales order's life, mirroring <c>PurchaseOrderStatus</c> on the buy side.
/// Submitted orders are confirmed inline, or wait in <see cref="PendingApproval"/> while the shared
/// workflow platform decides when an approval definition is published. After confirmation the status is
/// derived from the lines -- <see cref="Reserved"/> once every goods line's open quantity is held,
/// <see cref="PartiallyDelivered"/>/<see cref="Delivered"/> as goods ship, <see cref="Invoiced"/> once
/// every line is billed -- so it can never disagree with the quantities it summarises.
/// </summary>
public enum SalesOrderStatus
{
    Draft = 1,
    Submitted = 2,
    PendingApproval = 3,
    Confirmed = 4,
    Reserved = 5,
    PartiallyDelivered = 6,
    Delivered = 7,
    Invoiced = 8,
    Cancelled = 9,
}

/// <summary>
/// A customer's confirmed order (spec §16, §187 "Order"): priced exactly like the invoice it will become
/// (<see cref="PricedSalesDocument"/>), then reserved against stock, delivered (<see cref="DeliveryNote"/>)
/// and invoiced, line by line and possibly in parts. Each <see cref="SalesOrderLine"/> keeps its own
/// reserved/delivered/invoiced quantities; this aggregate guards the transitions and the header status.
/// Moving real stock is the application layer's job (it holds the Inventory ledger), exactly as a
/// <c>GoodsReceipt</c>'s handler posts the ledger for a purchase order.
/// </summary>
public sealed class SalesOrder : PricedSalesDocument
{
    public string Number { get; private set; } = null!;

    public DateOnly OrderDate { get; private set; }

    /// <summary>The warehouse goods ship from. Required once any line sells an item.</summary>
    public Guid? WarehouseId { get; private set; }

    public DateOnly? RequestedDeliveryDate { get; private set; }

    /// <summary>The accepted quotation this order was raised from, if any.</summary>
    public Guid? SourceQuotationId { get; private set; }

    public SalesOrderStatus Status { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    private readonly List<SalesOrderLine> _lines = [];

    public IReadOnlyCollection<SalesOrderLine> Lines => _lines.AsReadOnly();

    public override DateOnly PricingDate => OrderDate;

    private SalesOrder()
    {
    }

    public static SalesOrder Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        DateOnly orderDate,
        Guid? warehouseId,
        string? description = null,
        Guid? contractId = null,
        Guid? salespersonId = null,
        DateOnly? requestedDeliveryDate = null,
        Guid? sourceQuotationId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse cannot be an empty id.", nameof(warehouseId));

        if (sourceQuotationId == Guid.Empty)
            throw new ArgumentException("Source quotation cannot be an empty id.", nameof(sourceQuotationId));

        if (requestedDeliveryDate < orderDate)
            throw new ArgumentException("Delivery cannot be requested before the order date.", nameof(requestedDeliveryDate));

        var order = new SalesOrder
        {
            OrderDate = orderDate,
            WarehouseId = warehouseId,
            RequestedDeliveryDate = requestedDeliveryDate,
            SourceQuotationId = sourceQuotationId,
            Status = SalesOrderStatus.Draft,
        };

        order.SetParty(customerId, contractId, salespersonId, description);

        var number = numberFactory(order.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Sales order number is required.", nameof(numberFactory));

        order.Number = number.Trim();

        return order;
    }

    /// <summary>Prices the lines through the Discount Engine, once -- a draft is replaced by cancelling it.</summary>
    public IReadOnlyList<SalesOrderLine> SetLines(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms? discounts = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (Status != SalesOrderStatus.Draft)
            throw new InvalidOperationException($"Lines can only be set while the order is in Draft status (current: {Status}).");

        if (_lines.Count > 0)
            throw new InvalidOperationException("The order already has its lines -- cancel it and create a new one to change them.");

        if (WarehouseId is null && lines.Any(l => l.ItemId is not null))
            throw new ArgumentException("An order that sells items needs a warehouse to ship them from.", nameof(lines));

        var pricing = PriceLines(lines, discounts ?? InvoiceDiscountTerms.None);

        for (var i = 0; i < lines.Count; i++)
            _lines.Add(SalesOrderLine.Create(Id, i + 1, lines[i], pricing[i]));

        SetTotals(_lines);

        return Lines.ToList();
    }

    public void Submit()
    {
        if (Status != SalesOrderStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a sales order in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot submit a sales order with no lines.");

        Status = SalesOrderStatus.Submitted;
        AddDomainEvent(new SalesOrderSubmittedDomainEvent(Id, Number, CustomerId, Total));
    }

    /// <summary>Marks that the order is waiting on the shared workflow platform's decision.</summary>
    public void MarkPendingApproval()
    {
        if (Status != SalesOrderStatus.Submitted)
            throw new InvalidOperationException($"Cannot send a {Status} sales order for approval.");

        Status = SalesOrderStatus.PendingApproval;
    }

    /// <summary>Puts an order the workflow approved back to Submitted when it can no longer be confirmed as it stands (its
    /// customer's credit or the sales controls changed while it waited), so a person confirms it where those checks apply.</summary>
    public void ReturnToSubmitted()
    {
        if (Status != SalesOrderStatus.PendingApproval)
            throw new InvalidOperationException($"Only an order awaiting approval goes back to Submitted (current: {Status}).");

        Status = SalesOrderStatus.Submitted;
    }

    /// <summary>The business commits to the order (spec §16 "Order Confirmation"), inline or by workflow approval.</summary>
    public void Confirm(DateTimeOffset confirmedAt)
    {
        if (Status is not (SalesOrderStatus.Submitted or SalesOrderStatus.PendingApproval))
            throw new InvalidOperationException($"Cannot confirm a sales order in {Status} status.");

        Status = SalesOrderStatus.Confirmed;
        ConfirmedAt = confirmedAt;
    }

    /// <summary>
    /// Cancels an order nothing has yet shipped or been billed against. Any stock still held for it must
    /// be released first (<see cref="ReleaseReservation"/>) -- refusing otherwise keeps a cancelled order
    /// from leaving units stranded in the Reserved bucket where nobody else can sell them.
    /// </summary>
    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (Status is SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.Delivered or SalesOrderStatus.Invoiced or SalesOrderStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a sales order in {Status} status.");

        if (_lines.Any(l => l.DeliveredQuantity > 0 || l.InvoicedQuantity > 0))
            throw new InvalidOperationException("Cannot cancel a sales order that has been delivered or invoiced against.");

        if (_lines.Any(l => l.ReservedQuantity > 0))
            throw new InvalidOperationException("Release the order's reserved stock before cancelling it.");

        Status = SalesOrderStatus.Cancelled;
        CancelledAt = cancelledAt;
    }

    /// <summary>Records stock held for a line (spec §126): it has left Available but is still On Hand.</summary>
    public void RecordReservation(Guid lineId, decimal quantity)
    {
        EnsureFulfilling("reserve stock for");
        Line(lineId).Reserve(quantity);
        RefreshStatus();
    }

    public void ReleaseReservation(Guid lineId, decimal quantity)
    {
        if (Status is SalesOrderStatus.Draft or SalesOrderStatus.Cancelled)
            throw new InvalidOperationException($"A {Status} sales order holds no stock.");

        Line(lineId).ReleaseReserved(quantity);
        RefreshStatus();
    }

    /// <summary>Records goods shipped on a line. Returns how much of it came out of the line's reservation
    /// -- the rest was never held and must be taken from Available stock.</summary>
    public decimal RecordDelivery(Guid lineId, decimal quantity)
    {
        EnsureFulfilling("deliver");
        var fromReserved = Line(lineId).Deliver(quantity);
        RefreshStatus();
        return fromReserved;
    }

    /// <summary>Takes back goods recorded as shipped when their delivery note is voided before it was invoiced: they are
    /// open to deliver again. Reservations are not restored -- the stock goes back to Available for anyone.</summary>
    public void ReverseDelivery(Guid lineId, decimal quantity)
    {
        if (Status is not (SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.Delivered))
            throw new InvalidOperationException($"A {Status} sales order has no delivery to take back.");

        Line(lineId).UndoDeliver(quantity);
        RefreshStatus();
    }

    public void RecordInvoicing(Guid lineId, decimal quantity)
    {
        if (Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.Reserved or SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.Delivered))
            throw new InvalidOperationException($"Cannot invoice a sales order in {Status} status.");

        Line(lineId).Invoice(quantity);
        RefreshStatus();
    }

    /// <summary>Hands quantity back for invoicing when the invoice that billed it is cancelled or voided.</summary>
    public void ReverseInvoicing(Guid lineId, decimal quantity)
    {
        if (Status is SalesOrderStatus.Draft or SalesOrderStatus.Submitted or SalesOrderStatus.PendingApproval or SalesOrderStatus.Cancelled)
            throw new InvalidOperationException($"A {Status} sales order has nothing invoiced.");

        Line(lineId).ReverseInvoice(quantity);
        RefreshStatus();
    }

    private void EnsureFulfilling(string action)
    {
        if (Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.Reserved or SalesOrderStatus.PartiallyDelivered))
            throw new InvalidOperationException($"Cannot {action} a sales order in {Status} status -- it must be confirmed and not yet fully delivered.");
    }

    private void RefreshStatus()
    {
        var goods = _lines.Where(l => l.RequiresDelivery).ToList();

        Status = _lines.All(l => l.IsFullyInvoiced) ? SalesOrderStatus.Invoiced
            : goods.Any(l => l.DeliveredQuantity > 0) ? (goods.All(l => l.OpenToDeliver == 0) ? SalesOrderStatus.Delivered : SalesOrderStatus.PartiallyDelivered)
            : goods.Count > 0 && goods.All(l => l.OpenToReserve == 0) ? SalesOrderStatus.Reserved
            : SalesOrderStatus.Confirmed;
    }

    private SalesOrderLine Line(Guid lineId) =>
        _lines.FirstOrDefault(l => l.Id == lineId)
        ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this sales order.");
}

/// <summary>
/// One priced line of a <see cref="SalesOrder"/> and how far it has got. A goods line (one with an
/// <see cref="PricedSalesLine.ItemId"/>) moves Ordered → Reserved → Delivered → Invoiced and can only be
/// billed for what has shipped; a service line has nothing to ship and is billed straight from the order
/// (spec §16 "Direct Invoice"). <see cref="ReservedQuantity"/> is what is held right now and not yet
/// shipped, so Quantity = open + reserved + delivered at every step.
/// </summary>
public sealed class SalesOrderLine : PricedSalesLine
{
    public Guid SalesOrderId { get; private set; }

    /// <summary>Optional override carried to the invoice; null leaves the invoice's own revenue account.</summary>
    public Guid? RevenueAccountId { get; private set; }

    public decimal ReservedQuantity { get; private set; }

    public decimal DeliveredQuantity { get; private set; }

    public decimal InvoicedQuantity { get; private set; }

    public bool RequiresDelivery => ItemId is not null;

    /// <summary>Not yet shipped and not yet held.</summary>
    public decimal OpenToReserve => RequiresDelivery ? Quantity - DeliveredQuantity - ReservedQuantity : 0m;

    public decimal OpenToDeliver => RequiresDelivery ? Quantity - DeliveredQuantity : 0m;

    /// <summary>What can be billed now: shipped-but-unbilled goods, or the unbilled rest of a service.</summary>
    public decimal InvoiceableQuantity => (RequiresDelivery ? DeliveredQuantity : Quantity) - InvoicedQuantity;

    public bool IsFullyInvoiced => InvoicedQuantity >= Quantity;

    private SalesOrderLine()
    {
    }

    internal static SalesOrderLine Create(Guid salesOrderId, int lineNumber, InvoiceLineDraft draft, InvoiceLinePricing pricing)
    {
        if (draft.AccountId == Guid.Empty)
            throw new ArgumentException("Revenue account cannot be an empty id.", nameof(draft));

        var line = new SalesOrderLine { SalesOrderId = salesOrderId, RevenueAccountId = draft.AccountId };
        line.Price(lineNumber, draft, pricing);
        return line;
    }

    internal void Reserve(decimal quantity)
    {
        Positive(quantity);

        if (!RequiresDelivery)
            throw new InvalidOperationException($"Line {LineNumber} is a service; there is no stock to reserve.");

        if (quantity > OpenToReserve)
            throw new InvalidOperationException($"Line {LineNumber} has only {OpenToReserve} left to reserve.");

        ReservedQuantity += quantity;
    }

    internal void ReleaseReserved(decimal quantity)
    {
        Positive(quantity);

        if (quantity > ReservedQuantity)
            throw new InvalidOperationException($"Line {LineNumber} holds only {ReservedQuantity}.");

        ReservedQuantity -= quantity;
    }

    /// <summary>Held stock ships first -- it was set aside for exactly this -- so the reservation shrinks by
    /// what shipped, up to what it held.</summary>
    internal decimal Deliver(decimal quantity)
    {
        Positive(quantity);

        if (!RequiresDelivery)
            throw new InvalidOperationException($"Line {LineNumber} is a service; it is invoiced directly, not delivered.");

        if (quantity > OpenToDeliver)
            throw new InvalidOperationException($"Line {LineNumber} has only {OpenToDeliver} left to deliver; {quantity} would over-deliver it.");

        var fromReserved = Math.Min(quantity, ReservedQuantity);
        ReservedQuantity -= fromReserved;
        DeliveredQuantity += quantity;

        return fromReserved;
    }

    internal void UndoDeliver(decimal quantity)
    {
        Positive(quantity);

        if (quantity > DeliveredQuantity - InvoicedQuantity)
            throw new InvalidOperationException($"Line {LineNumber} has only {DeliveredQuantity - InvoicedQuantity} delivered and not yet invoiced to take back.");

        DeliveredQuantity -= quantity;
    }

    internal void Invoice(decimal quantity)
    {
        Positive(quantity);

        if (quantity > InvoiceableQuantity)
        {
            throw new InvalidOperationException(RequiresDelivery
                ? $"Line {LineNumber} has only {InvoiceableQuantity} delivered and not yet invoiced."
                : $"Line {LineNumber} has only {InvoiceableQuantity} left to invoice.");
        }

        InvoicedQuantity += quantity;
    }

    internal void ReverseInvoice(decimal quantity)
    {
        Positive(quantity);

        if (quantity > InvoicedQuantity)
            throw new InvalidOperationException($"Line {LineNumber} has only {InvoicedQuantity} invoiced.");

        InvoicedQuantity -= quantity;
    }

    private static void Positive(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
    }
}
