using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AP purchase invoice (spec §14). The AP mirror of <see cref="SalesInvoice"/>: Dr
/// Expense / Cr Payable instead of Dr Receivable / Cr Revenue. Posting one is an application-layer
/// orchestration -- this aggregate doesn't build its own <see cref="JournalEntry"/> (that would blur
/// the aggregate boundary); it only records the resulting entry's id once the application layer has
/// created and posted it. Only a single payable/expense line pair is supported so far -- no line
/// items, no tax, no multi-currency.
///
/// <see cref="ExpenseAccountId"/> is debited regardless of what it actually is -- normally a real
/// Expense account, but <see cref="LinkToGoodsReceipt"/> can repoint it at the Goods-Received-Not-
/// Invoiced liability instead, so this same field also carries the debit side for an invoice that
/// clears a prior inventory receipt's accrual rather than booking a fresh expense.</summary>
public sealed class PurchaseInvoice : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly InvoiceDate { get; private set; }

    public string? Description { get; private set; }

    public Guid PayableAccountId { get; private set; }

    public Guid ExpenseAccountId { get; private set; }

    /// <summary>Set by <see cref="LinkToGoodsReceipt"/> -- the Inventory-side three-way-match record
    /// (spec §6.10/§25.2) this invoice clears the accrued Goods-Received-Not-Invoiced liability for.
    /// Null for an invoice that isn't inventory-sourced (the common case today, since Billing has no
    /// line items yet -- see the class doc on why per-line matching itself is out of scope).</summary>
    public Guid? PurchaseInvoiceReferenceId { get; private set; }

    /// <summary>The number printed on the supplier's own invoice, as keyed (spec §102 duplicate supplier invoice).</summary>
    public string? SupplierInvoiceNumber { get; private set; }

    /// <summary>
    /// <see cref="SupplierInvoiceNumber"/> reduced to its letters and digits, upper-cased, so "inv-0042", "INV 0042" and
    /// "INV0042" are recognised as the same invoice. Uniqueness is enforced on this, per supplier.
    /// </summary>
    public string? SupplierInvoiceKey { get; private set; }

    /// <summary>
    /// Why a person with the authority accepted a three-way-match variance and let the invoice post
    /// anyway (spec §21). Null when the match was clean or there was nothing to match against.
    /// </summary>
    public string? MatchOverrideReason { get; private set; }

    public string? MatchOverriddenBy { get; private set; }

    public DateTimeOffset? MatchOverriddenAt { get; private set; }

    public bool IsMatchOverridden => MatchOverriddenAt is not null;

    public decimal Amount { get; private set; }

    public PurchaseInvoiceStatus Status { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? VoidJournalEntryId { get; private set; }

    public decimal AmountPaid { get; private set; }

    public decimal AmountCredited { get; private set; }

    public decimal Balance => Amount - AmountPaid - AmountCredited;

    private PurchaseInvoice()
    {
    }

    public static PurchaseInvoice Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
        Guid fiscalPeriodId,
        DateOnly invoiceDate,
        Guid payableAccountId,
        Guid expenseAccountId,
        decimal amount,
        string? description = null,
        string? supplierInvoiceNumber = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (payableAccountId == Guid.Empty || expenseAccountId == Guid.Empty)
            throw new ArgumentException("Payable and expense accounts are required.", nameof(payableAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Invoice amount must be greater than zero.");

        var supplierKey = NormalizeSupplierInvoiceNumber(supplierInvoiceNumber);

        if (!string.IsNullOrWhiteSpace(supplierInvoiceNumber) && supplierKey is null)
            throw new ArgumentException("The supplier invoice number must contain at least one letter or digit.", nameof(supplierInvoiceNumber));

        var invoice = new PurchaseInvoice
        {
            SupplierId = supplierId,
            FiscalPeriodId = fiscalPeriodId,
            InvoiceDate = invoiceDate,
            Description = description?.Trim(),
            PayableAccountId = payableAccountId,
            ExpenseAccountId = expenseAccountId,
            Amount = amount,
            Status = PurchaseInvoiceStatus.Draft,
            SupplierInvoiceNumber = supplierKey is null ? null : supplierInvoiceNumber!.Trim(),
            SupplierInvoiceKey = supplierKey,
        };

        var number = numberFactory(invoice.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Invoice number is required.", nameof(numberFactory));

        invoice.Number = number.Trim();

        return invoice;
    }

    /// <summary>The comparison form of a supplier's invoice number: letters and digits only, upper-cased. Null when nothing is left.</summary>
    public static string? NormalizeSupplierInvoiceNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var key = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        return key.Length == 0 ? null : key;
    }

    /// <summary>Repoints <see cref="ExpenseAccountId"/> at the Goods-Received-Not-Invoiced account
    /// and records which Inventory-side three-way-match record this invoice clears (spec §6.10) --
    /// only before posting, since posting is what actually fixes the debit account into a real
    /// <see cref="JournalEntry"/> line. There is deliberately no check here that <see cref="Amount"/>
    /// matches the reference's own invoiced amount: a real price variance is exactly what that
    /// record's own <c>MatchStatus</c> already exists to flag for review, not something Billing
    /// should refuse to link over.</summary>
    public void LinkToGoodsReceipt(Guid purchaseInvoiceReferenceId, Guid goodsReceivedNotInvoicedAccountId)
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot link an invoice in {Status} status -- it must still be Draft.");

        if (purchaseInvoiceReferenceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice reference is required.", nameof(purchaseInvoiceReferenceId));

        if (goodsReceivedNotInvoicedAccountId == Guid.Empty)
            throw new ArgumentException("Goods-received-not-invoiced account is required.", nameof(goodsReceivedNotInvoicedAccountId));

        PurchaseInvoiceReferenceId = purchaseInvoiceReferenceId;
        ExpenseAccountId = goodsReceivedNotInvoicedAccountId;

        // An override accepted a specific match; a different receipt is a different match.
        MatchOverrideReason = null;
        MatchOverriddenBy = null;
        MatchOverriddenAt = null;
    }

    /// <summary>
    /// Records that the variance against the goods receipt was reviewed and accepted. Only a linked Draft
    /// has a match to override, and the reason is mandatory: this is the audit trail for paying more than
    /// (or for less than) what was ordered and received.
    /// </summary>
    public void OverrideMatch(string reason, string overriddenBy, DateTimeOffset at)
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot override the match on an invoice in {Status} status -- it must still be Draft.");

        if (PurchaseInvoiceReferenceId is null)
            throw new InvalidOperationException("The invoice is not linked to a goods receipt, so there is no match to override.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to override a match variance.", nameof(reason));

        if (string.IsNullOrWhiteSpace(overriddenBy))
            throw new ArgumentException("Who overrode the match is required.", nameof(overriddenBy));

        MatchOverrideReason = reason.Trim();
        MatchOverriddenBy = overriddenBy.Trim();
        MatchOverriddenAt = at;
    }

    public void MarkPosted(Guid journalEntryId)
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot post an invoice in {Status} status.");

        Status = PurchaseInvoiceStatus.Posted;
        JournalEntryId = journalEntryId;

        AddDomainEvent(new PurchaseInvoicePostedDomainEvent(Id, Number, SupplierId, Amount, InvoiceDate));
    }

    public void MarkVoided(Guid reversalJournalEntryId)
    {
        if (Status != PurchaseInvoiceStatus.Posted)
            throw new InvalidOperationException($"Cannot void an invoice in {Status} status.");

        Status = PurchaseInvoiceStatus.Voided;
        VoidJournalEntryId = reversalJournalEntryId;
    }

    public void Cancel()
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel an invoice in {Status} status -- a Posted invoice must be voided, not cancelled.");

        Status = PurchaseInvoiceStatus.Cancelled;
    }

    /// <summary>Mirrors SalesInvoice.ApplyPayment -- reachable from Posted or PartiallyPaid,
    /// overpayment rejected rather than accepted.</summary>
    public void ApplyPayment(decimal amount)
    {
        if (Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a payment to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Payment of {amount} would exceed the remaining balance of {Balance}.");

        AmountPaid += amount;
        Status = Balance == 0 ? PurchaseInvoiceStatus.Paid : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors <see cref="SalesInvoice.ApplyCreditNote"/> for the AP side (a Supplier
    /// Debit Note, spec §14) -- a non-cash reduction of what's owed, posted as its own Journal
    /// Entry (Dr the invoice's own payable account, Cr the invoice's expense account).</summary>
    public void ApplyDebitNote(decimal amount)
    {
        if (Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a debit note to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Debit note amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Debit note of {amount} would exceed the remaining balance of {Balance}.");

        AmountCredited += amount;
        Status = Balance == 0 ? PurchaseInvoiceStatus.Paid : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors SalesInvoice.UndoPayment -- reachable from Paid or PartiallyPaid only.</summary>
    public void UndoPayment(decimal amount)
    {
        if (Status is not (PurchaseInvoiceStatus.Paid or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a payment on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > AmountPaid)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountPaid} has been paid.");

        AmountPaid -= amount;
        Status = Balance == Amount ? PurchaseInvoiceStatus.Posted : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors <see cref="SalesInvoice.UndoCreditNote"/> for the AP side.</summary>
    public void UndoDebitNote(decimal amount)
    {
        if (Status is not (PurchaseInvoiceStatus.Paid or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a debit note on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Debit note amount must be greater than zero.");

        if (amount > AmountCredited)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountCredited} has been credited.");

        AmountCredited -= amount;
        Status = Balance == Amount ? PurchaseInvoiceStatus.Posted : PurchaseInvoiceStatus.PartiallyPaid;
    }
}
