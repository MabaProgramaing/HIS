using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AR sales invoice (spec §16): a header plus one or more <see cref="SalesInvoiceLine"/>s,
/// each with its own quantity, price, discount, revenue account and tax. The header totals are kept in
/// step with the lines by <see cref="AddLine"/> and stored, so aging, credit-limit and reconciliation
/// queries keep reading <see cref="Amount"/> (the grand total) straight from the table. Posting is an
/// application-layer orchestration -- this aggregate doesn't build its own <see cref="JournalEntry"/>
/// (that would blur the aggregate boundary); it only records the resulting entry's id once the
/// application layer has created and posted it, mirroring how <see cref="JournalEntry.CreateReversal"/>
/// is orchestrated externally too. Every document amount is in the invoice's own transaction currency
/// (<see cref="CurrencyCode"/>, spec §44), converted at the rate fixed when it was drafted.
/// <see cref="Balance"/> can be reduced two ways: cash received (<see cref="ApplyPayment"/>) or a non-cash Customer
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

    /// <summary>The revenue account a line uses when it doesn't name its own, and the one a Customer
    /// Credit Note debits.</summary>
    public Guid RevenueAccountId { get; private set; }

    /// <summary>Where output tax is credited. Required before any taxed line can be added.</summary>
    public Guid? TaxAccountId { get; private set; }

    /// <summary>The contract the sale is made under, which makes its contract discounts apply (spec §42).</summary>
    public Guid? ContractId { get; private set; }

    /// <summary>A discount picked for the whole invoice (e.g. a coupon) -- or <see cref="HeaderDiscountType"/>
    /// for a manual one, never both. Either feeds the Invoice stage of the calculation order.</summary>
    public Guid? DiscountRuleSetId { get; private set; }

    public InvoiceDiscountType? HeaderDiscountType { get; private set; }

    public decimal HeaderDiscountValue { get; private set; }

    /// <summary>Sum of every line's quantity x unit price, before discount.</summary>
    public decimal Subtotal { get; private set; }

    public decimal DiscountTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    /// <summary>The grand total: <see cref="Subtotal"/> - <see cref="DiscountTotal"/> + <see cref="TaxTotal"/>.
    /// Kept under its original name because every payment, credit-note and report path reads it.</summary>
    public decimal Amount { get; private set; }

    public decimal NetTotal => Subtotal - DiscountTotal;

    public SalesInvoiceStatus Status { get; private set; }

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

    /// <summary>What the receivable account was booked at in the base currency when the invoice posted.</summary>
    public decimal BaseAmount { get; private set; }

    /// <summary>How much of <see cref="BaseAmount"/> payments and credit notes have cleared off the receivable -- at this
    /// invoice's own rate, so the difference against a settlement rate is realized exchange gain/loss (spec §46), and
    /// <see cref="BaseBalance"/> always equals what the receivable account still carries for this invoice.</summary>
    public decimal BaseAmountSettled { get; private set; }

    public decimal BaseBalance => BaseAmount - BaseAmountSettled;

    /// <summary>The salesperson this invoice's revenue is attributed to for commission/performance
    /// reporting (spec §19) -- null means unattributed. Assigned separately via
    /// <see cref="AssignSalesperson"/> rather than baked into <see cref="Create"/>'s own parameter
    /// list, the same reasoning <c>Account.Reclassify</c> already established for a dimension that
    /// usually gets decided after the fact, not at creation time.</summary>
    public Guid? SalespersonId { get; private set; }

    /// <summary>The Sales Order this invoice bills, when it was raised from one (spec §16, §187) -- directly
    /// for services, or through <see cref="DeliveryNoteId"/> for delivered goods. Kept so cancelling or
    /// voiding the invoice can hand the quantities back to the order for invoicing again.</summary>
    public Guid? SalesOrderId { get; private set; }

    public Guid? DeliveryNoteId { get; private set; }

    private readonly List<SalesInvoiceLine> _lines = [];

    public IReadOnlyCollection<SalesInvoiceLine> Lines => _lines.AsReadOnly();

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
        Guid? taxAccountId = null,
        string? description = null,
        Guid? contractId = null,
        DocumentCurrency? currency = null,
        Guid? companyId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        currency = currency?.Validated();

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (contractId == Guid.Empty)
            throw new ArgumentException("Contract cannot be an empty id.", nameof(contractId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (receivableAccountId == Guid.Empty || revenueAccountId == Guid.Empty)
            throw new ArgumentException("Receivable and revenue accounts are required.", nameof(receivableAccountId));

        if (taxAccountId == Guid.Empty)
            throw new ArgumentException("Tax account cannot be an empty id.", nameof(taxAccountId));

        var invoice = new SalesInvoice
        {
            CustomerId = customerId,
            FiscalPeriodId = fiscalPeriodId,
            InvoiceDate = invoiceDate,
            Description = description?.Trim(),
            ReceivableAccountId = receivableAccountId,
            RevenueAccountId = revenueAccountId,
            TaxAccountId = taxAccountId,
            ContractId = contractId,
            CurrencyCode = currency?.Code,
            ExchangeRate = currency?.Rate ?? 1m,
            ExchangeRateDate = currency?.RateDate,
            ExchangeRateSource = currency?.Source,
            CompanyId = companyId,
            Status = SalesInvoiceStatus.Draft
        };

        var number = numberFactory(invoice.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Invoice number is required.", nameof(numberFactory));

        invoice.Number = number.Trim();

        return invoice;
    }

    /// <summary>Records the order (and delivery) this draft bills. Only before its lines are set, since
    /// the lines are what carry the order's quantities over.</summary>
    public void RaiseFrom(Guid salesOrderId, Guid? deliveryNoteId)
    {
        if (salesOrderId == Guid.Empty)
            throw new ArgumentException("Sales order is required.", nameof(salesOrderId));

        if (deliveryNoteId == Guid.Empty)
            throw new ArgumentException("Delivery note cannot be an empty id.", nameof(deliveryNoteId));

        if (Status != SalesInvoiceStatus.Draft || _lines.Count > 0)
            throw new InvalidOperationException("An invoice's source order can only be set on a new draft, before its lines.");

        SalesOrderId = salesOrderId;
        DeliveryNoteId = deliveryNoteId;
    }

    /// <summary>The parties and date discounts are matched against. The customer's group is not part of
    /// the invoice, so the caller supplies it.</summary>
    public DiscountParty DiscountPartyFor(Guid? customerGroupId) =>
        new(DiscountDirection.Sales, InvoiceDate, CustomerId, customerGroupId, ContractId: ContractId);

    /// <summary>Prices every line at once through the Discount Engine (<see cref="InvoicePricing"/>) and
    /// fixes the totals. All at once because an invoice-level discount is shared across the lines, so no
    /// line's amounts are final until every line is known -- and only once, because a Draft is replaced by
    /// cancelling it, never edited.</summary>
    public IReadOnlyList<SalesInvoiceLine> SetLines(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms? discounts = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (Status != SalesInvoiceStatus.Draft)
            throw new InvalidOperationException($"Lines can only be set while the invoice is in Draft status (current: {Status}).");

        if (_lines.Count > 0)
            throw new InvalidOperationException("The invoice already has its lines -- cancel it and create a new one to change them.");

        if (lines.Any(l => l.Tax is not null) && TaxAccountId is null)
            throw new InvalidOperationException("A taxed line needs the invoice to have a tax account to credit the tax to.");

        discounts ??= InvoiceDiscountTerms.None;
        var pricing = InvoicePricing.Calculate(lines, DiscountPartyFor(discounts.CustomerGroupId), discounts);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = SalesInvoiceLine.Create(i + 1, lines[i], lines[i].AccountId ?? RevenueAccountId, pricing[i]);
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

    /// <summary>Retags which salesperson this invoice's revenue is attributed to -- reversible and
    /// unrestricted by <see cref="Status"/>, the same freedom <c>Account.Reclassify</c> allows for
    /// its own after-the-fact dimension.</summary>
    public void AssignSalesperson(Guid? salespersonId) => SalespersonId = salespersonId;

    /// <param name="baseAmount">What the receivable was booked at in the base currency. Required for a foreign-currency
    /// invoice; a base-currency one is booked at its own <see cref="Amount"/>.</param>
    public void MarkPosted(Guid journalEntryId, decimal? baseAmount = null)
    {
        if (Status != SalesInvoiceStatus.Draft)
            throw new InvalidOperationException($"Cannot post an invoice in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot post an invoice with no lines.");

        if (baseAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(baseAmount), "The base-currency amount cannot be negative.");

        BaseAmount = baseAmount ?? InBaseCurrency(Amount);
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
    public void ApplyPayment(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a payment to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Payment of {amount} would exceed the remaining balance of {Balance}.");

        BaseAmountSettled += CheckedBaseShare(baseAmount ?? InBaseCurrency(amount));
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
    public void ApplyCreditNote(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot apply a credit note to an invoice in {Status} status -- it must be Posted or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit note amount must be greater than zero.");

        if (amount > Balance)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Credit note of {amount} would exceed the remaining balance of {Balance}.");

        BaseAmountSettled += CheckedBaseShare(baseAmount ?? InBaseCurrency(amount));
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
    public void UndoPayment(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (SalesInvoiceStatus.Paid or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a payment on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (amount > AmountPaid)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountPaid} has been paid.");

        BaseAmountSettled -= CheckedBaseUndo(baseAmount ?? InBaseCurrency(amount));
        AmountPaid -= amount;
        Status = Balance == Amount ? SalesInvoiceStatus.Posted : SalesInvoiceStatus.PartiallyPaid;
    }

    /// <summary>The inverse of <see cref="ApplyCreditNote"/>, used when a <see cref="CustomerCreditNote"/>
    /// is cancelled. Reachable from Paid or PartiallyPaid only -- there is always a credit note to
    /// undo by construction, since a credit note can only have reached either status by having
    /// applied at least this same amount already.</summary>
    public void UndoCreditNote(decimal amount, decimal? baseAmount = null)
    {
        if (Status is not (SalesInvoiceStatus.Paid or SalesInvoiceStatus.PartiallyPaid))
            throw new InvalidOperationException($"Cannot undo a credit note on an invoice in {Status} status -- it must be Paid or PartiallyPaid.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit note amount must be greater than zero.");

        if (amount > AmountCredited)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot undo {amount} -- only {AmountCredited} has been credited.");

        BaseAmountSettled -= CheckedBaseUndo(baseAmount ?? InBaseCurrency(amount));
        AmountCredited -= amount;
        Status = Balance == Amount ? SalesInvoiceStatus.Posted : SalesInvoiceStatus.PartiallyPaid;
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
