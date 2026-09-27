using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AP purchase invoice (spec §14). The AP mirror of <see cref="SalesInvoice"/>: a header
/// plus <see cref="PurchaseInvoiceLine"/>s, posting Dr Expense (per line) / Dr Input Tax / Cr Payable.
/// Posting one is an application-layer orchestration -- this aggregate doesn't build its own
/// <see cref="JournalEntry"/> (that would blur the aggregate boundary); it only records the resulting
/// entry's id once the application layer has created and posted it. Every document amount is in the
/// invoice's own transaction currency (<see cref="CurrencyCode"/>, spec §44), converted at the rate fixed
/// when it was drafted.
///
/// <see cref="ExpenseAccountId"/> and each line's own expense account are debited regardless of what
/// they actually are -- normally a real Expense account, but <see cref="LinkToGoodsReceipt"/> can
/// repoint them all at the Goods-Received-Not-Invoiced liability instead, so the same fields also carry
/// the debit side for an invoice that clears a prior inventory receipt's accrual rather than booking a
/// fresh expense.</summary>
public sealed class PurchaseInvoice : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly InvoiceDate { get; private set; }

    public string? Description { get; private set; }

    public Guid PayableAccountId { get; private set; }

    /// <summary>The expense account a line uses when it doesn't name its own, and the one a Supplier
    /// Debit Note credits.</summary>
    public Guid ExpenseAccountId { get; private set; }

    /// <summary>Where recoverable input tax is debited. Required before any taxed line can be added.</summary>
    public Guid? TaxAccountId { get; private set; }

    /// <summary>Set by <see cref="LinkToGoodsReceipt"/> -- the Inventory-side three-way-match record
    /// (spec §6.10/§25.2) this invoice clears the accrued Goods-Received-Not-Invoiced liability for.
    /// Null for an invoice that isn't inventory-sourced (a service or expense purchase). Matching is
    /// per invoice, not per line: the reference itself carries one invoiced amount for the receipt.</summary>
    public Guid? PurchaseInvoiceReferenceId { get; private set; }

    /// <summary>The posted landed cost whose third-party charges this invoice bills (spec §131-132): its lines then debit
    /// that landed cost's accrual instead of an expense, clearing what the landed cost booked. Null otherwise.</summary>
    public Guid? LandedCostAllocationId { get; private set; }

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

    /// <summary>The contract the purchase is made under, which makes its contract discounts apply (spec §42).</summary>
    public Guid? ContractId { get; private set; }

    /// <summary>A discount picked for the whole invoice -- or <see cref="HeaderDiscountType"/> for a manual
    /// one, never both. Either feeds the Invoice stage of the calculation order.</summary>
    public Guid? DiscountRuleSetId { get; private set; }

    public InvoiceDiscountType? HeaderDiscountType { get; private set; }

    public decimal HeaderDiscountValue { get; private set; }

    /// <summary>Sum of every line's quantity x unit price, before discount.</summary>
    public decimal Subtotal { get; private set; }

    public decimal DiscountTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    /// <summary>The grand total: <see cref="Subtotal"/> - <see cref="DiscountTotal"/> + <see cref="TaxTotal"/>.
    /// Kept under its original name because every payment, debit-note and report path reads it.</summary>
    public decimal Amount { get; private set; }

    /// <summary>What the goods and services themselves cost, before tax -- the figure a three-way match
    /// compares against what was received, since a goods receipt is valued without tax.</summary>
    public decimal NetTotal => Subtotal - DiscountTotal;

    public PurchaseInvoiceStatus Status { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? VoidJournalEntryId { get; private set; }

    public decimal AmountPaid { get; private set; }

    public decimal AmountCredited { get; private set; }

    public decimal Balance => Amount - AmountPaid - AmountCredited;

    /// <summary>The transaction currency (spec §44) every document amount above is in. Null only on invoices from
    /// before multi-currency that were never backfilled -- they, like every invoice with no
    /// <see cref="ExchangeRateSource"/>, are in the base currency.</summary>
    /// <summary>The group company whose books this document belongs to (spec §47): every line it posts is tagged with it,
    /// so the company's own statements, the intercompany reconciliation and the consolidation see it. Null for a
    /// single-company setup, where documents post without a company as they always did.</summary>
    public Guid? CompanyId { get; private set; }

    /// <summary>The branch the document was raised at (spec §7); its journal lines carry it. Null when not tracked.</summary>
    public Guid? BranchId { get; private set; }

    public void AssignBranch(Guid? branchId)
    {
        if (branchId == Guid.Empty)
            throw new ArgumentException("Branch cannot be an empty id.", nameof(branchId));

        BranchId = branchId;
    }

    public string? CurrencyCode { get; private set; }

    /// <summary>Base-currency units per unit of <see cref="CurrencyCode"/>, fixed when the invoice was drafted.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    public DateOnly? ExchangeRateDate { get; private set; }

    /// <summary>Where <see cref="ExchangeRate"/> came from; null for a base-currency invoice, where nothing was looked up.</summary>
    public ExchangeRateSource? ExchangeRateSource { get; private set; }

    public bool IsForeignCurrency => ExchangeRateSource is not null;

    /// <summary>What the payable account was booked at in the base currency when the invoice posted.</summary>
    public decimal BaseAmount { get; private set; }

    /// <summary>How much of <see cref="BaseAmount"/> payments and debit notes have cleared off the payable -- at this
    /// invoice's own rate, so the difference against a settlement rate is realized exchange gain/loss (spec §46), and
    /// <see cref="BaseBalance"/> always equals what the payable account still carries for this invoice.</summary>
    public decimal BaseAmountSettled { get; private set; }

    public decimal BaseBalance => BaseAmount - BaseAmountSettled;

    private readonly List<PurchaseInvoiceLine> _lines = [];

    public IReadOnlyCollection<PurchaseInvoiceLine> Lines => _lines.AsReadOnly();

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
        Guid? taxAccountId = null,
        string? description = null,
        string? supplierInvoiceNumber = null,
        Guid? contractId = null,
        DocumentCurrency? currency = null,
        Guid? companyId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        currency = currency?.Validated();

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (contractId == Guid.Empty)
            throw new ArgumentException("Contract cannot be an empty id.", nameof(contractId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (payableAccountId == Guid.Empty || expenseAccountId == Guid.Empty)
            throw new ArgumentException("Payable and expense accounts are required.", nameof(payableAccountId));

        if (taxAccountId == Guid.Empty)
            throw new ArgumentException("Tax account cannot be an empty id.", nameof(taxAccountId));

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
            TaxAccountId = taxAccountId,
            CurrencyCode = currency?.Code,
            ExchangeRate = currency?.Rate ?? 1m,
            ExchangeRateDate = currency?.RateDate,
            ExchangeRateSource = currency?.Source,
            CompanyId = companyId,
            Status = PurchaseInvoiceStatus.Draft,
            SupplierInvoiceNumber = supplierKey is null ? null : supplierInvoiceNumber!.Trim(),
            SupplierInvoiceKey = supplierKey,
            ContractId = contractId,
        };

        var number = numberFactory(invoice.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Invoice number is required.", nameof(numberFactory));

        invoice.Number = number.Trim();

        return invoice;
    }

    public DiscountParty DiscountPartyFor() =>
        new(DiscountDirection.Purchase, InvoiceDate, SupplierId: SupplierId, ContractId: ContractId);

    /// <summary>Mirrors <see cref="SalesInvoice.SetLines"/>. A line's <see cref="InvoiceLineDraft.AccountId"/>
    /// null uses the invoice's own <see cref="ExpenseAccountId"/> -- which, on an invoice already linked to a
    /// goods receipt, is the GRNI account every line then debits regardless.</summary>
    public IReadOnlyList<PurchaseInvoiceLine> SetLines(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms? discounts = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Lines can only be set while the invoice is in Draft status (current: {Status}).");

        if (_lines.Count > 0)
            throw new InvalidOperationException("The invoice already has its lines -- cancel it and create a new one to change them.");

        if (lines.Any(l => l.Tax is not null) && TaxAccountId is null)
            throw new InvalidOperationException("A taxed line needs the invoice to have a tax account to debit the tax to.");

        discounts ??= InvoiceDiscountTerms.None;
        var pricing = InvoicePricing.Calculate(lines, DiscountPartyFor(), discounts);

        for (var i = 0; i < lines.Count; i++)
        {
            var debitAccountId = PurchaseInvoiceReferenceId is null ? lines[i].AccountId ?? ExpenseAccountId : ExpenseAccountId;
            var line = PurchaseInvoiceLine.Create(i + 1, lines[i], debitAccountId, pricing[i]);
            line.AssignToInvoice(Id);
            _lines.Add(line);
        }

        DiscountRuleSetId = discounts.DiscountRuleSet?.Id;
        HeaderDiscountType = discounts.DiscountType;
        HeaderDiscountValue = discounts.DiscountValue;

        Subtotal = _lines.Sum(l => l.GrossAmount);
        DiscountTotal = _lines.Sum(l => l.DiscountAmount);
        TaxTotal = _lines.Sum(l => l.TaxAmount);
        Amount = Subtotal - DiscountTotal + TaxTotal;

        return Lines.ToList();
    }

    /// <summary>The comparison form of a supplier's invoice number (spec §102 duplicate detection).</summary>
    public static string? NormalizeSupplierInvoiceNumber(string? value) => GreenLand.Domain.Common.ExternalReferenceKey.Normalize(value);

    /// <summary>Repoints <see cref="ExpenseAccountId"/> and every line's expense account at the
    /// Goods-Received-Not-Invoiced account and records which Inventory-side three-way-match record this
    /// invoice clears (spec §6.10) -- only before posting, since posting is what actually fixes the
    /// debit accounts into a real <see cref="JournalEntry"/>. Tax is untouched: the receipt accrued the
    /// goods' value without tax, so only the net amounts clear GRNI. There is deliberately no check here
    /// that <see cref="NetTotal"/> matches the reference's own invoiced amount: a real price variance is exactly what that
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

        foreach (var line in _lines)
            line.RepointExpenseAccount(goodsReceivedNotInvoicedAccountId);

        // An override accepted a specific match; a different receipt is a different match.
        MatchOverrideReason = null;
        MatchOverriddenBy = null;
        MatchOverriddenAt = null;
    }

    /// <summary>Bills the third-party charges of a posted landed cost: every line is repointed at the accrual the landed
    /// cost credited, so posting this invoice clears it rather than booking the charge a second time as expense.</summary>
    public void LinkToLandedCost(Guid landedCostAllocationId, Guid accrualAccountId)
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot link an invoice in {Status} status -- it must still be Draft.");

        if (landedCostAllocationId == Guid.Empty)
            throw new ArgumentException("Landed cost is required.", nameof(landedCostAllocationId));

        if (accrualAccountId == Guid.Empty)
            throw new ArgumentException("The landed cost accrual account is required.", nameof(accrualAccountId));

        if (PurchaseInvoiceReferenceId is not null)
            throw new InvalidOperationException("This invoice bills a goods receipt; a landed cost's third-party charges are billed on their own invoice.");

        LandedCostAllocationId = landedCostAllocationId;
        ExpenseAccountId = accrualAccountId;

        foreach (var line in _lines)
            line.RepointExpenseAccount(accrualAccountId);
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

    /// <param name="baseAmount">What the payable was booked at in the base currency. Required for a foreign-currency
    /// invoice; a base-currency one is booked at its own <see cref="Amount"/>.</param>
    public void MarkPosted(Guid journalEntryId, decimal? baseAmount = null)
    {
        if (Status != PurchaseInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot post an invoice in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot post an invoice with no lines.");

        if (baseAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(baseAmount), "The base-currency amount cannot be negative.");

        BaseAmount = baseAmount ?? InBaseCurrency(Amount);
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
    public void ApplyPayment(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a payment to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Payment of {amount} would exceed the remaining balance of {Balance}.");

        BaseAmountSettled += CheckedBaseShare(baseAmount ?? InBaseCurrency(amount));
        AmountPaid += amount;
        Status = Balance == 0 ? PurchaseInvoiceStatus.Paid : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors <see cref="SalesInvoice.ApplyCreditNote"/> for the AP side (a Supplier
    /// Debit Note, spec §14) -- a non-cash reduction of what's owed, posted as its own Journal
    /// Entry (Dr the invoice's own payable account, Cr the invoice's expense account).</summary>
    public void ApplyDebitNote(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (PurchaseInvoiceStatus.Posted or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a debit note to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Debit note amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Debit note of {amount} would exceed the remaining balance of {Balance}.");

        BaseAmountSettled += CheckedBaseShare(baseAmount ?? InBaseCurrency(amount));
        AmountCredited += amount;
        Status = Balance == 0 ? PurchaseInvoiceStatus.Paid : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors SalesInvoice.UndoPayment -- reachable from Paid or PartiallyPaid only.</summary>
    public void UndoPayment(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (PurchaseInvoiceStatus.Paid or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a payment on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > AmountPaid)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountPaid} has been paid.");

        BaseAmountSettled -= CheckedBaseUndo(baseAmount ?? InBaseCurrency(amount));
        AmountPaid -= amount;
        Status = Balance == Amount ? PurchaseInvoiceStatus.Posted : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>Mirrors <see cref="SalesInvoice.UndoCreditNote"/> for the AP side.</summary>
    public void UndoDebitNote(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (PurchaseInvoiceStatus.Paid or PurchaseInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a debit note on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Debit note amount must be greater than zero.");

        if (amount > AmountCredited)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountCredited} has been credited.");

        BaseAmountSettled -= CheckedBaseUndo(baseAmount ?? InBaseCurrency(amount));
        AmountCredited -= amount;
        Status = Balance == Amount ? PurchaseInvoiceStatus.Posted : PurchaseInvoiceStatus.PartiallyPaid;
    }

    /// <summary>The base-currency value of settling <paramref name="amount"/> of this invoice at the invoice's own rate
    /// (spec §46: the gap to the settlement rate is realized gain/loss). Settling everything still open clears exactly
    /// the open base balance, so a run of partial settlements never leaves a rounding residue on the account.</summary>
    public decimal BaseShareOf(decimal amount, Func<decimal, decimal> toBaseCurrency)
    {
        ArgumentNullException.ThrowIfNull(toBaseCurrency);

        return amount >= Balance ? BaseBalance : Math.Min(toBaseCurrency(amount * ExchangeRate), BaseBalance);
    }

    private decimal InBaseCurrency(decimal amount) => IsForeignCurrency
        ? throw new InvalidOperationException($"Invoice '{Number}' is in {CurrencyCode} -- its base-currency value must be given.")
        : amount;

    private decimal CheckedBaseShare(decimal baseShare) => baseShare >= 0 && baseShare <= BaseBalance
        ? baseShare
        : throw new ArgumentOutOfRangeException(nameof(baseShare), $"A base-currency share of {baseShare} is outside the open base balance of {BaseBalance}.");

    private decimal CheckedBaseUndo(decimal baseShare) => baseShare >= 0 && baseShare <= BaseAmountSettled
        ? baseShare
        : throw new ArgumentOutOfRangeException(nameof(baseShare), $"Cannot undo a base-currency share of {baseShare} -- only {BaseAmountSettled} has been settled.");
}
