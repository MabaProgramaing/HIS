using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AR sales invoice (spec §16). Posting one is an application-layer orchestration --
/// this aggregate doesn't build its own <see cref="JournalEntry"/> (that would blur the aggregate
/// boundary); it only records the resulting entry's id once the application layer has created and
/// posted it, mirroring how <see cref="JournalEntry.CreateReversal"/> is orchestrated externally
/// too. Only a single receivable/revenue line pair is supported so far -- no line items, no tax,
/// no multi-currency (spec §39 Tax Engine, §42 Discount Engine are not built).</summary>
public sealed class SalesInvoice : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly InvoiceDate { get; private set; }

    public string? Description { get; private set; }

    public Guid ReceivableAccountId { get; private set; }

    public Guid RevenueAccountId { get; private set; }

    public decimal Amount { get; private set; }

    public SalesInvoiceStatus Status { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? VoidJournalEntryId { get; private set; }

    public Guid? PaymentId { get; private set; }

    private SalesInvoice()
    {
    }

    public static SalesInvoice Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        Guid fiscalPeriodId,
        DateOnly invoiceDate,
        Guid receivableAccountId,
        Guid revenueAccountId,
        decimal amount,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (receivableAccountId == Guid.Empty || revenueAccountId == Guid.Empty)
            throw new ArgumentException("Receivable and revenue accounts are required.", nameof(receivableAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Invoice amount must be greater than zero.");

        var invoice = new SalesInvoice
        {
            CustomerId = customerId,
            FiscalPeriodId = fiscalPeriodId,
            InvoiceDate = invoiceDate,
            Description = description?.Trim(),
            ReceivableAccountId = receivableAccountId,
            RevenueAccountId = revenueAccountId,
            Amount = amount,
            Status = SalesInvoiceStatus.Draft
        };

        var number = numberFactory(invoice.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Invoice number is required.", nameof(numberFactory));

        invoice.Number = number.Trim();

        return invoice;
    }

    public void MarkPosted(Guid journalEntryId)
    {
        if (Status != SalesInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot post an invoice in {Status} status.");

        Status = SalesInvoiceStatus.Posted;
        JournalEntryId = journalEntryId;
    }

    public void MarkVoided(Guid reversalJournalEntryId)
    {
        if (Status != SalesInvoiceStatus.Posted)
            throw new InvalidOperationException($"Cannot void an invoice in {Status} status.");

        Status = SalesInvoiceStatus.Voided;
        VoidJournalEntryId = reversalJournalEntryId;
    }

    public void Cancel()
    {
        if (Status != SalesInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel an invoice in {Status} status -- a Posted invoice must be voided, not cancelled.");

        Status = SalesInvoiceStatus.Cancelled;
    }

    /// <summary>Only reachable from Posted, and only for the invoice's full amount -- this codebase
    /// doesn't support partial payments (spec §80 Payment Allocation), so there is no intermediate
    /// Partially Paid state to pass through.</summary>
    public void MarkPaid(Guid paymentId)
    {
        if (Status != SalesInvoiceStatus.Posted)
            throw new InvalidOperationException($"Cannot mark an invoice in {Status} status as paid -- only a Posted invoice can be paid.");

        Status = SalesInvoiceStatus.Paid;
        PaymentId = paymentId;
    }
}
