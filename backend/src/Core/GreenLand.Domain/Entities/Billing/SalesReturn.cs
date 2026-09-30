using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Goods (or services) a customer hands back against a posted <see cref="SalesInvoice"/> (spec §16 "Sales Returns",
/// §184, §186), line by line and possibly for part of a line's quantity. Like a <see cref="CustomerCreditNote"/> the
/// document is itself the source event: its handler posts the journal entry (Dr Revenue per account, Dr Output Tax,
/// Cr Receivable) and reverses the tax transactions in the same transaction, and -- when the invoice billed a
/// <see cref="DeliveryNote"/> -- puts the stock back at what it cost when it shipped, which the inventory bridge
/// journals as Dr Inventory / Cr Cost of Goods Sold. Posted on creation; there is no cancel, because the stock it
/// returned may already have been sold again.
/// </summary>
public sealed class SalesReturn : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SalesInvoiceId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly ReturnDate { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>The delivery the goods came from, whose warehouse they go back into. Null when the invoice billed
    /// no delivery (a service, or goods invoiced directly), so nothing is restocked.</summary>
    public Guid? DeliveryNoteId { get; private set; }

    public Guid? WarehouseId { get; private set; }

    public decimal NetAmount { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal Amount => NetAmount + TaxAmount;

    public Guid JournalEntryId { get; private set; }

    private readonly List<SalesReturnLine> _lines = [];

    public IReadOnlyCollection<SalesReturnLine> Lines => _lines.AsReadOnly();

    private SalesReturn()
    {
    }

    public static SalesReturn Create(
        Func<Guid, string> numberFactory,
        SalesInvoice invoice,
        Guid fiscalPeriodId,
        DateOnly returnDate,
        Guid? warehouseId,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);
        ArgumentNullException.ThrowIfNull(invoice);

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid or SalesInvoiceStatus.Paid))
            throw new InvalidOperationException($"Goods can only be returned against a posted invoice (invoice {invoice.Number} is {invoice.Status}).");

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (invoice.DeliveryNoteId is not null && warehouseId is null)
            throw new ArgumentException("Goods from a delivery go back into its warehouse.", nameof(warehouseId));

        var salesReturn = new SalesReturn
        {
            SalesInvoiceId = invoice.Id,
            CustomerId = invoice.CustomerId,
            FiscalPeriodId = fiscalPeriodId,
            ReturnDate = returnDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DeliveryNoteId = invoice.DeliveryNoteId,
            WarehouseId = invoice.DeliveryNoteId is null ? null : warehouseId,
        };

        var number = numberFactory(salesReturn.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Sales return number is required.", nameof(numberFactory));

        salesReturn.Number = number.Trim();

        return salesReturn;
    }

    /// <summary>
    /// Returns <paramref name="quantity"/> of an invoice line. <paramref name="alreadyReturned"/> is what earlier
    /// returns took back from the same line; the invariant (spec §218) is that a line never takes back more than
    /// was sold. The last of a line's quantity takes back exactly the rest of its net, so a run of partial returns
    /// sums to the line to the cent whatever their rounding.
    /// </summary>
    public SalesReturnLine AddLine(SalesInvoiceLine invoiceLine, decimal quantity, SalesReturnLineHistory alreadyReturned, decimal taxAmount, RoundingRule rounding)
    {
        ArgumentNullException.ThrowIfNull(invoiceLine);
        ArgumentNullException.ThrowIfNull(rounding);

        if (invoiceLine.SalesInvoiceId != SalesInvoiceId)
            throw new InvalidOperationException($"Line {invoiceLine.LineNumber} does not belong to the returned invoice.");

        if (_lines.Any(l => l.SalesInvoiceLineId == invoiceLine.Id))
            throw new InvalidOperationException($"Invoice line {invoiceLine.LineNumber} appears once per return.");

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be greater than zero.");

        var open = invoiceLine.Quantity - alreadyReturned.Quantity;

        if (quantity > open)
        {
            throw new InvalidOperationException(
                $"Line {invoiceLine.LineNumber} sold {invoiceLine.Quantity} and {alreadyReturned.Quantity} has already been returned -- at most {open} can come back.");
        }

        var net = quantity == open
            ? invoiceLine.NetAmount - alreadyReturned.NetAmount
            : rounding.Round(invoiceLine.NetAmount * quantity / invoiceLine.Quantity);

        var line = SalesReturnLine.Create(Id, _lines.Count + 1, invoiceLine, quantity, net, taxAmount, restock: WarehouseId is not null && invoiceLine.ItemId is not null);
        _lines.Add(line);

        NetAmount = _lines.Sum(l => l.NetAmount);
        TaxAmount = _lines.Sum(l => l.TaxAmount);

        return line;
    }

    public void MarkPosted(Guid journalEntryId)
    {
        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (_lines.Count == 0)
            throw new InvalidOperationException("A return with no lines returns nothing.");

        JournalEntryId = journalEntryId;
    }
}

/// <summary>What earlier returns already took back from one invoice line.</summary>
public sealed record SalesReturnLineHistory(decimal Quantity, decimal NetAmount)
{
    public static readonly SalesReturnLineHistory None = new(0m, 0m);
}

public sealed class SalesReturnLine : AuditableEntity
{
    public Guid SalesReturnId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid SalesInvoiceLineId { get; private set; }

    public Guid? ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal NetAmount { get; private set; }

    public decimal TaxAmount { get; private set; }

    public Guid RevenueAccountId { get; private set; }

    /// <summary>Whether the goods went back on the shelf (and their cost of sale was reversed).</summary>
    public bool Restocked { get; private set; }

    private SalesReturnLine()
    {
    }

    internal static SalesReturnLine Create(
        Guid salesReturnId, int lineNumber, SalesInvoiceLine invoiceLine, decimal quantity, decimal netAmount, decimal taxAmount, bool restock)
    {
        if (netAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(netAmount), "Returned net cannot be negative.");

        if (taxAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(taxAmount), "Returned tax cannot be negative.");

        return new SalesReturnLine
        {
            SalesReturnId = salesReturnId,
            LineNumber = lineNumber,
            SalesInvoiceLineId = invoiceLine.Id,
            ItemId = invoiceLine.ItemId,
            Quantity = quantity,
            NetAmount = netAmount,
            TaxAmount = taxAmount,
            RevenueAccountId = invoiceLine.RevenueAccountId,
            Restocked = restock,
        };
    }
}
