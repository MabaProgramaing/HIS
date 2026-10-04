using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Goods a customer sent back after they were delivered and invoiced (spec §184-185 "Sales Returns"). Recording one is the
/// source event, like a payment: in one transaction the goods go back on the shelf at the cost they left at (reversing
/// their cost of goods sold) and a <see cref="CustomerCreditNote"/> takes back exactly the returned lines' revenue and tax
/// off the invoice (<see cref="CustomerCreditNoteId"/>). A delivery that was never invoiced is voided instead.
/// </summary>
public sealed class SalesReturn : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid DeliveryNoteId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public DateOnly ReturnDate { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>The credit note raised for the returned lines; set once it is issued.</summary>
    public Guid? CustomerCreditNoteId { get; private set; }

    /// <summary>What the credit note gave back, in the invoice's currency.</summary>
    public decimal CreditAmount { get; private set; }

    private readonly List<SalesReturnLine> _lines = [];

    public IReadOnlyCollection<SalesReturnLine> Lines => _lines.AsReadOnly();

    private SalesReturn()
    {
    }

    public static SalesReturn Create(
        Func<Guid, string> numberFactory, Guid deliveryNoteId, Guid salesInvoiceId, Guid customerId, Guid warehouseId, DateOnly returnDate, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (deliveryNoteId == Guid.Empty || salesInvoiceId == Guid.Empty || customerId == Guid.Empty || warehouseId == Guid.Empty)
            throw new ArgumentException("The delivery, its invoice, the customer and the warehouse are all required.", nameof(deliveryNoteId));

        var salesReturn = new SalesReturn
        {
            DeliveryNoteId = deliveryNoteId,
            SalesInvoiceId = salesInvoiceId,
            CustomerId = customerId,
            WarehouseId = warehouseId,
            ReturnDate = returnDate,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };

        var number = numberFactory(salesReturn.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Number is required.", nameof(numberFactory));

        salesReturn.Number = number.Trim();
        return salesReturn;
    }

    /// <param name="unitCost">What the goods cost when they left -- they come back at the same figure.</param>
    public SalesReturnLine AddLine(Guid deliveryNoteLineId, Guid itemId, decimal quantity, decimal unitCost)
    {
        if (_lines.Any(l => l.DeliveryNoteLineId == deliveryNoteLineId))
            throw new InvalidOperationException("A delivery line appears once per return.");

        var line = SalesReturnLine.Create(Id, _lines.Count + 1, deliveryNoteLineId, itemId, quantity, unitCost);
        _lines.Add(line);
        return line;
    }

    public void AttachCreditNote(Guid creditNoteId, decimal creditAmount)
    {
        if (creditNoteId == Guid.Empty)
            throw new ArgumentException("Credit note is required.", nameof(creditNoteId));

        if (CustomerCreditNoteId is not null)
            throw new InvalidOperationException($"Return {Number} already has its credit note.");

        CustomerCreditNoteId = creditNoteId;
        CreditAmount = creditAmount;
    }
}

public sealed class SalesReturnLine : AuditableEntity
{
    public Guid SalesReturnId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid DeliveryNoteLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitCost { get; private set; }

    private SalesReturnLine()
    {
    }

    internal static SalesReturnLine Create(Guid salesReturnId, int lineNumber, Guid deliveryNoteLineId, Guid itemId, decimal quantity, decimal unitCost)
    {
        if (deliveryNoteLineId == Guid.Empty || itemId == Guid.Empty)
            throw new ArgumentException("The delivery line and its item are required.", nameof(deliveryNoteLineId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be greater than zero.");

        if (unitCost < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "A cost cannot be negative.");

        return new SalesReturnLine
        {
            SalesReturnId = salesReturnId,
            LineNumber = lineNumber,
            DeliveryNoteLineId = deliveryNoteLineId,
            ItemId = itemId,
            Quantity = quantity,
            UnitCost = unitCost,
        };
    }
}
