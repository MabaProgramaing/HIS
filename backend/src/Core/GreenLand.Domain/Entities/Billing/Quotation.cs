using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §16, §112: a quotation's life. <see cref="Superseded"/> is a revision replaced by a newer
/// one (spec §16 "Quote Versions"); <see cref="Converted"/> is an accepted quotation a Sales Order was
/// raised from -- kept apart from Accepted so the same quotation can never become two orders.
/// <see cref="PendingApproval"/> is a quotation sent while a quotation approval workflow is published: it reaches
/// the customer (becomes Sent) only once approved (spec §16 "Quotation Approval").</summary>
public enum QuotationStatus
{
    Draft = 1,
    Sent = 2,
    Accepted = 3,
    Rejected = 4,
    Expired = 5,
    Superseded = 6,
    Converted = 7,
    Cancelled = 8,

    /// <summary>Sent for internal approval (spec §55) before it may go to the customer; only while an approval
    /// workflow is published -- without one a quotation is sent straight away.</summary>
    PendingApproval = 9,
}

/// <summary>
/// A priced offer to a customer (spec §16, §187 "Quote"). Every revision is its own row sharing the
/// <see cref="Number"/> and counting up <see cref="Revision"/>, so what was offered at each step stays on
/// record exactly as it was sent -- a sent quotation is never edited, it is revised (<see cref="Revise"/>).
/// Accepting one is what allows a <see cref="SalesOrder"/> to be raised from it without re-keying anything.
/// </summary>
public sealed class Quotation : PricedSalesDocument
{
    public string Number { get; private set; } = null!;

    /// <summary>1 for the first issue; each <see cref="Revise"/> adds one.</summary>
    public int Revision { get; private set; }

    public Guid? PreviousRevisionId { get; private set; }

    public DateOnly QuotationDate { get; private set; }

    /// <summary>The last day the customer may accept the offer at these prices.</summary>
    public DateOnly ValidUntil { get; private set; }

    public QuotationStatus Status { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>When the customer accepted or rejected it, or it lapsed.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>The order raised from it, once <see cref="QuotationStatus.Converted"/>.</summary>
    public Guid? SalesOrderId { get; private set; }

    private readonly List<QuotationLine> _lines = [];

    public IReadOnlyCollection<QuotationLine> Lines => _lines.AsReadOnly();

    public override DateOnly PricingDate => QuotationDate;

    private Quotation()
    {
    }

    public static Quotation Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        DateOnly quotationDate,
        DateOnly validUntil,
        string? description = null,
        Guid? contractId = null,
        Guid? salespersonId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        var quotation = New(customerId, quotationDate, validUntil, description, contractId, salespersonId);

        var number = numberFactory(quotation.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Quotation number is required.", nameof(numberFactory));

        quotation.Number = number.Trim();
        quotation.Revision = 1;

        return quotation;
    }

    private static Quotation New(
        Guid customerId, DateOnly quotationDate, DateOnly validUntil, string? description, Guid? contractId, Guid? salespersonId)
    {
        if (validUntil < quotationDate)
            throw new ArgumentException("A quotation cannot expire before the date it is issued.", nameof(validUntil));

        var quotation = new Quotation
        {
            QuotationDate = quotationDate,
            ValidUntil = validUntil,
            Status = QuotationStatus.Draft,
        };

        quotation.SetParty(customerId, contractId, salespersonId, description);

        return quotation;
    }

    /// <summary>Prices the lines through the Discount Engine, once -- a quotation is changed by revising it.</summary>
    public IReadOnlyList<QuotationLine> SetLines(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms? discounts = null)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException($"Lines can only be set while the quotation is in Draft status (current: {Status}).");

        if (_lines.Count > 0)
            throw new InvalidOperationException("The quotation already has its lines -- revise it to change them.");

        var pricing = PriceLines(lines, discounts ?? InvoiceDiscountTerms.None);

        for (var i = 0; i < lines.Count; i++)
            _lines.Add(QuotationLine.Create(Id, i + 1, lines[i], pricing[i]));

        SetTotals(_lines);

        return Lines.ToList();
    }

    public void Send(DateTimeOffset sentAt)
    {
        if (Status != QuotationStatus.Draft)
            throw new InvalidOperationException($"Only a Draft quotation can be sent (current: {Status}).");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot send a quotation with no lines.");

        Status = QuotationStatus.Sent;
        SentAt = sentAt;
        AddDomainEvent(new Events.Billing.QuotationSentDomainEvent(Id, Number, Revision, CustomerId, Total));
    }

    /// <summary>Holds a just-sent quotation back until the approval workflow decides; it is not with the customer yet.</summary>
    public void HoldForApproval()
    {
        if (Status != QuotationStatus.Sent)
            throw new InvalidOperationException($"Only a just-sent quotation can be held for approval (current: {Status}).");

        Status = QuotationStatus.PendingApproval;
        SentAt = null;
    }

    /// <summary>The workflow approved it: it goes to the customer now.</summary>
    public void ReleaseApproved(DateTimeOffset sentAt)
    {
        if (Status != QuotationStatus.PendingApproval)
            throw new InvalidOperationException($"Only a quotation awaiting approval can be released (current: {Status}).");

        Status = QuotationStatus.Sent;
        SentAt = sentAt;
    }

    /// <summary>The customer takes the offer. Refused once <see cref="ValidUntil"/> has passed -- prices
    /// offered for a window cannot be accepted outside it; the quotation is revised instead.</summary>
    public void Accept(DateOnly asOf, DateTimeOffset acceptedAt)
    {
        if (Status != QuotationStatus.Sent)
            throw new InvalidOperationException($"Only a Sent quotation can be accepted (current: {Status}).");

        if (asOf > ValidUntil)
            throw new InvalidOperationException($"The quotation expired on {ValidUntil:yyyy-MM-dd}; revise it to offer new terms.");

        Status = QuotationStatus.Accepted;
        ClosedAt = acceptedAt;
    }

    public void Reject(DateTimeOffset rejectedAt)
    {
        if (Status != QuotationStatus.Sent)
            throw new InvalidOperationException($"Only a Sent quotation can be rejected (current: {Status}).");

        Status = QuotationStatus.Rejected;
        ClosedAt = rejectedAt;
    }

    public void Expire(DateOnly asOf, DateTimeOffset expiredAt)
    {
        if (Status != QuotationStatus.Sent)
            throw new InvalidOperationException($"Only a Sent quotation can expire (current: {Status}).");

        if (asOf <= ValidUntil)
            throw new InvalidOperationException($"The quotation is valid until {ValidUntil:yyyy-MM-dd}.");

        Status = QuotationStatus.Expired;
        ClosedAt = expiredAt;
    }

    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (Status is not (QuotationStatus.Draft or QuotationStatus.Sent or QuotationStatus.PendingApproval))
            throw new InvalidOperationException($"Only a Draft, Sent or pending quotation can be cancelled (current: {Status}).");
        if (Status is not (QuotationStatus.Draft or QuotationStatus.Sent or QuotationStatus.PendingApproval))
            throw new InvalidOperationException($"Only a Draft, Sent or pending quotation can be cancelled (current: {Status}).");

        Status = QuotationStatus.Cancelled;
        ClosedAt = cancelledAt;
    }

    /// <summary>
    /// Starts the next version (spec §16 "Quote Versions"): a new Draft under the same number, for the same
    /// customer, contract and salesperson, whose lines the caller sets -- and this one becomes Superseded,
    /// so only the latest revision can be sent or accepted. An accepted or converted quotation is a
    /// commitment and is not revised.
    /// </summary>
    public Quotation Revise(DateOnly quotationDate, DateOnly validUntil)
    {
        if (Status is not (QuotationStatus.Draft or QuotationStatus.Sent or QuotationStatus.PendingApproval or QuotationStatus.Rejected or QuotationStatus.Expired))
            throw new InvalidOperationException($"A {Status} quotation cannot be revised.");

        var next = New(CustomerId, quotationDate, validUntil, Description, ContractId, SalespersonId);
        next.Number = Number;
        next.Revision = Revision + 1;
        next.PreviousRevisionId = Id;
        next.AssignCompany(CompanyId);
        next.SetCurrency(CurrencyCode, ExchangeRate);

        Status = QuotationStatus.Superseded;

        return next;
    }

    public void MarkConverted(Guid salesOrderId)
    {
        if (salesOrderId == Guid.Empty)
            throw new ArgumentException("Sales order is required.", nameof(salesOrderId));

        if (Status != QuotationStatus.Accepted)
            throw new InvalidOperationException($"Only an Accepted quotation can become a sales order (current: {Status}).");

        Status = QuotationStatus.Converted;
        SalesOrderId = salesOrderId;
    }
}

/// <summary>One priced line of a <see cref="Quotation"/>. <see cref="RevenueAccountId"/> is an optional
/// override carried through to the invoice; null leaves the invoice's own revenue account.</summary>
public sealed class QuotationLine : PricedSalesLine
{
    public Guid QuotationId { get; private set; }

    public Guid? RevenueAccountId { get; private set; }

    private QuotationLine()
    {
    }

    internal static QuotationLine Create(Guid quotationId, int lineNumber, InvoiceLineDraft draft, InvoiceLinePricing pricing)
    {
        if (draft.AccountId == Guid.Empty)
            throw new ArgumentException("Revenue account cannot be an empty id.", nameof(draft));

        var line = new QuotationLine { QuotationId = quotationId, RevenueAccountId = draft.AccountId };
        line.Price(lineNumber, draft, pricing);
        return line;
    }
}
