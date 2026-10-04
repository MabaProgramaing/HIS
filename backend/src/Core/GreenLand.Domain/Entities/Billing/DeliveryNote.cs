using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A delivery note is recorded once the goods have left -- its stock is issued in the same
/// transaction -- so it starts <see cref="Delivered"/>; <see cref="Invoiced"/> once billed; <see cref="Voided"/> when
/// it is taken back before billing (the goods never really left).</summary>
public enum DeliveryNoteStatus
{
    Delivered = 1,
    Invoiced = 2,
    Voided = 3,
}

/// <summary>
/// What was actually shipped against a <see cref="SalesOrder"/> (spec §16 "Delivery Notes", "Partial
/// Deliveries", "Full Deliveries") -- the sell-side mirror of a <c>GoodsReceipt</c>. Creating one does not
/// by itself move stock: its handler issues one ledger movement per line out of the order's reservation
/// (and out of Available for anything that was never held), keeping "what shipped" (this) apart from
/// "what happened to stock" (the Inventory ledger). One delivery is billed by one invoice ("Invoice from
/// Delivery"), so several partial deliveries become several invoices.
/// </summary>
public sealed class DeliveryNote : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SalesOrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public DateOnly DeliveryDate { get; private set; }

    public string? Notes { get; private set; }

    public DeliveryNoteStatus Status { get; private set; }

    public Guid? SalesInvoiceId { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    private readonly List<DeliveryNoteLine> _lines = [];

    public IReadOnlyCollection<DeliveryNoteLine> Lines => _lines.AsReadOnly();

    private DeliveryNote()
    {
    }

    public static DeliveryNote Create(
        Func<Guid, string> numberFactory, Guid salesOrderId, Guid customerId, Guid warehouseId, DateOnly deliveryDate, string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (salesOrderId == Guid.Empty)
            throw new ArgumentException("Sales order is required.", nameof(salesOrderId));

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var note = new DeliveryNote
        {
            SalesOrderId = salesOrderId,
            CustomerId = customerId,
            WarehouseId = warehouseId,
            DeliveryDate = deliveryDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = DeliveryNoteStatus.Delivered,
        };

        var number = numberFactory(note.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Delivery note number is required.", nameof(numberFactory));

        note.Number = number.Trim();

        return note;
    }

    /// <summary>Records one order line's shipment. <paramref name="orderedQuantity"/> is kept beside what
    /// shipped so the note alone shows a short delivery for what it is.</summary>
    public DeliveryNoteLine AddLine(Guid salesOrderLineId, Guid itemId, decimal orderedQuantity, decimal quantity)
    {
        if (_lines.Any(l => l.SalesOrderLineId == salesOrderLineId))
            throw new InvalidOperationException("An order line appears once per delivery note.");

        var line = DeliveryNoteLine.Create(Id, _lines.Count + 1, salesOrderLineId, itemId, orderedQuantity, quantity);
        _lines.Add(line);
        return line;
    }

    public void MarkInvoiced(Guid salesInvoiceId)
    {
        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("Sales invoice is required.", nameof(salesInvoiceId));

        if (Status != DeliveryNoteStatus.Delivered)
            throw new InvalidOperationException($"Delivery note {Number} is already invoiced.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A delivery note with no lines has nothing to invoice.");

        Status = DeliveryNoteStatus.Invoiced;
        SalesInvoiceId = salesInvoiceId;
    }

    /// <summary>Takes the delivery back before it is invoiced -- shipped by mistake, or refused at the door. Its goods
    /// go back to stock and the order can deliver them again; once invoiced, a sales return is the way back instead.</summary>
    public void Void()
    {
        if (Status != DeliveryNoteStatus.Delivered)
            throw new InvalidOperationException(Status == DeliveryNoteStatus.Invoiced
                ? $"Delivery note {Number} is invoiced -- record a sales return against it instead."
                : $"Delivery note {Number} is already {Status}.");

        Status = DeliveryNoteStatus.Voided;
    }

    /// <summary>Records goods coming back from the customer on an invoiced delivery, never more than it shipped.</summary>
    public void RecordReturn(Guid lineId, decimal quantity)
    {
        if (Status != DeliveryNoteStatus.Invoiced)
            throw new InvalidOperationException($"Only an invoiced delivery is returned against; delivery note {Number} is {Status}.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to delivery note {Number}.");

        line.Return(quantity);
    }

    /// <summary>Makes the delivery billable again when the invoice raised from it is cancelled or voided.</summary>
    public void ReopenForInvoicing()
    {
        if (Status != DeliveryNoteStatus.Invoiced)
            throw new InvalidOperationException($"Delivery note {Number} is not invoiced.");

        Status = DeliveryNoteStatus.Delivered;
        SalesInvoiceId = null;
    }
}

public sealed class DeliveryNoteLine : AuditableEntity
{
    public Guid DeliveryNoteId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid SalesOrderLineId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>The order line's quantity when this shipped.</summary>
    public decimal OrderedQuantity { get; private set; }

    /// <summary>What actually shipped.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>What the customer has sent back of it since.</summary>
    public decimal ReturnedQuantity { get; private set; }

    public decimal ReturnableQuantity => Quantity - ReturnedQuantity;

    internal void Return(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be greater than zero.");

        if (quantity > ReturnableQuantity)
            throw new InvalidOperationException($"Line {LineNumber} has only {ReturnableQuantity} left that could come back.");

        ReturnedQuantity += quantity;
    }

    private DeliveryNoteLine()
    {
    }

    internal static DeliveryNoteLine Create(
        Guid deliveryNoteId, int lineNumber, Guid salesOrderLineId, Guid itemId, decimal orderedQuantity, decimal quantity)
    {
        if (salesOrderLineId == Guid.Empty)
            throw new ArgumentException("Sales order line is required.", nameof(salesOrderLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Delivered quantity must be greater than zero.");

        if (quantity > orderedQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A line cannot ship more than was ordered.");

        return new DeliveryNoteLine
        {
            DeliveryNoteId = deliveryNoteId,
            LineNumber = lineNumber,
            SalesOrderLineId = salesOrderLineId,
            ItemId = itemId,
            OrderedQuantity = orderedQuantity,
            Quantity = quantity,
        };
    }
}
