using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AR sales invoice (spec §16). Posting one is an application-layer orchestration --
/// this aggregate doesn't build its own <see cref="JournalEntry"/> (that would blur the aggregate
/// boundary); it only records the resulting entry's id once the application layer has created and
/// posted it, mirroring how <see cref="JournalEntry.CreateReversal"/> is orchestrated externally
/// too. Only a single receivable/revenue line pair is supported so far -- no line items, no tax,
/// no multi-currency (spec §39 Tax Engine, §42 Discount Engine are not built). <see cref="Balance"/>
/// can be reduced two ways: cash received (<see cref="ApplyPayment"/>) or a non-cash Customer
/// Credit Note (<see cref="ApplyCreditNote"/>, spec §10) -- tracked in separate fields since only
/// one of them represents money actually entering the business, even though both equally reduce
/// what the customer still owes.</summary>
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

    public decimal AmountPaid { get; private set; }

    public decimal AmountCredited { get; private set; }

    public decimal Balance => Amount - AmountPaid - AmountCredited;

    /// <summary>The salesperson this invoice's revenue is attributed to for commission/performance
    /// reporting (spec §19) -- null means unattributed. Assigned separately via
    /// <see cref="AssignSalesperson"/> rather than baked into <see cref="Create"/>'s own parameter
    /// list, the same reasoning <c>Account.Reclassify</c> already established for a dimension that
    /// usually gets decided after the fact, not at creation time.</summary>
    public Guid? SalespersonId { get; private set; }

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

    /// <summary>Retags which salesperson this invoice's revenue is attributed to -- reversible and
    /// unrestricted by <see cref="Status"/>, the same freedom <c>Account.Reclassify</c> allows for
    /// its own after-the-fact dimension.</summary>
    public void AssignSalesperson(Guid? salespersonId) => SalespersonId = salespersonId;

    public void MarkPosted(Guid journalEntryId)
    {
        if (Status != SalesInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot post an invoice in {Status} status.");

        Status = SalesInvoiceStatus.Posted;
        JournalEntryId = journalEntryId;

        AddDomainEvent(new SalesInvoicePostedDomainEvent(Id, Number, CustomerId, Amount, InvoiceDate));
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

    /// <summary>Reachable from Posted or PartiallyPaid. <paramref name="amount"/> must not exceed
    /// the remaining <see cref="Balance"/> -- overpayment is rejected outright (spec §79's Overpaid
    /// status is not built) rather than silently accepted and left for someone to reconcile later.
    /// Transitions to Paid once the balance reaches zero, otherwise PartiallyPaid.</summary>
    public void ApplyPayment(decimal amount)
    {
        if (Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a payment to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Payment of {amount} would exceed the remaining balance of {Balance}.");

        AmountPaid += amount;
        Status = Balance == 0 ? SalesInvoiceStatus.Paid : SalesInvoiceStatus.PartiallyPaid;
        RaisePaidIfSettled();
    }

    /// <summary>Reduces <see cref="Balance"/> the same way <see cref="ApplyPayment"/> does, but for
    /// a non-cash Customer Credit Note (spec §10) instead of cash received -- a goodwill adjustment,
    /// pricing correction, or similar reason no money changes hands for. The application layer posts
    /// its own Journal Entry (Dr the invoice's own revenue account, Cr the invoice's receivable
    /// account) rather than reusing the invoice's original posting entry, which stays untouched.
    /// Same status transitions and overpayment rejection as <see cref="ApplyPayment"/> -- this
    /// system has no separate "Written Off" status, so a balance credited down to zero is still
    /// just <see cref="SalesInvoiceStatus.Paid"/>, a deliberate simplification.</summary>
    public void ApplyCreditNote(decimal amount)
    {
        if (Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a credit note to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit note amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Credit note of {amount} would exceed the remaining balance of {Balance}.");

        AmountCredited += amount;
        Status = Balance == 0 ? SalesInvoiceStatus.Paid : SalesInvoiceStatus.PartiallyPaid;
        RaisePaidIfSettled();
    }

    private void RaisePaidIfSettled()
    {
        if (Status == SalesInvoiceStatus.Paid)
            AddDomainEvent(new SalesInvoicePaidDomainEvent(Id, Number, CustomerId, Amount));
    }

    /// <summary>The inverse of <see cref="ApplyPayment"/>, used when a <see cref="CustomerPayment"/>
    /// allocated against this invoice is cancelled. Reachable from Paid or PartiallyPaid only --
    /// there is always a payment to undo by construction, since a payment can only have reached
    /// either status by having applied at least this same amount already.</summary>
    public void UndoPayment(decimal amount)
    {
        if (Status is not (SalesInvoiceStatus.Paid or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a payment on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > AmountPaid)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountPaid} has been paid.");

        AmountPaid -= amount;
        Status = Balance == Amount ? SalesInvoiceStatus.Posted : SalesInvoiceStatus.PartiallyPaid;
    }

    /// <summary>The inverse of <see cref="ApplyCreditNote"/>, used when a <see cref="CustomerCreditNote"/>
    /// is cancelled. Reachable from Paid or PartiallyPaid only -- there is always a credit note to
    /// undo by construction, since a credit note can only have reached either status by having
    /// applied at least this same amount already.</summary>
    public void UndoCreditNote(decimal amount)
    {
        if (Status is not (SalesInvoiceStatus.Paid or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a credit note on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit note amount must be greater than zero.");

        if (amount > AmountCredited)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountCredited} has been credited.");

        AmountCredited -= amount;
        Status = Balance == Amount ? SalesInvoiceStatus.Posted : SalesInvoiceStatus.PartiallyPaid;
    }
}
