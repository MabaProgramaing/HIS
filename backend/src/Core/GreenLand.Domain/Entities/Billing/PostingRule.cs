using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Well-known business events a <see cref="PostingRule"/> can be configured for (spec §83's
/// own example event, "SalesInvoicePosted", plus its Accounts Payable mirror). Deliberately a fixed
/// catalog, not free text an admin types in -- an event name is a system concept a command handler
/// looks up by exact string, the same reasoning <c>WebhookEventTypes</c> already follows for its own
/// fixed catalog.</summary>
public static class PostingRuleEvents
{
    public const string SalesInvoicePosted = "SalesInvoicePosted";
    public const string PurchaseInvoicePosted = "PurchaseInvoicePosted";

    /// <summary>A landed cost allocation posted (spec §131-132). Debit is the default expense account for
    /// charges classified as Expense; Credit is the accrual a third party's charges are owed on until their
    /// own invoice clears it. Inventory-cost charges debit the inventory accounts from the Inventory posting
    /// map, not this rule, so stock value lands wherever the receipt itself put it.</summary>
    public const string LandedCostPosted = "LandedCostPosted";

    /// <summary>A foreign-currency invoice settled at a rate different from the one it was booked at (spec §46 realized
    /// FX gain/loss). Debit is the exchange loss account, Credit the exchange gain account.</summary>
    public const string ExchangeDifferenceRealized = "ExchangeDifferenceRealized";

    /// <summary>A transaction between two group companies (spec §49). Debit is the Due From (intercompany receivable)
    /// account, Credit the Due To (intercompany payable) account; each side is tagged with its company and partner.</summary>
    public const string IntercompanyTransactionPosted = "IntercompanyTransactionPosted";

    /// <summary>Discounts given on sales, kept apart from revenue (spec §11): with this rule's Debit account configured,
    /// sales invoices credit revenue at the undiscounted price and debit the discount here, so gross sales and the
    /// discounts given are both visible in the ledger. Without it revenue is credited net, as before.</summary>
    public const string SalesDiscountGranted = "SalesDiscountGranted";

    /// <summary>The difference when cash is rounded to the smallest coin in use (spec §94 cash rounding): Debit is the
    /// account a customer paying a little less is charged to, Credit the one a little more is taken to.</summary>
    public const string CashRoundingDifference = "CashRoundingDifference";

    public static readonly IReadOnlyList<string> All =
        [SalesInvoicePosted, PurchaseInvoicePosted, LandedCostPosted, ExchangeDifferenceRealized, IntercompanyTransactionPosted,
            SalesDiscountGranted, CashRoundingDifference];
}

/// <summary>Spec §83's Accounting Rules Engine: instead of a command handler hardcoding which GL
/// accounts a business event posts to, an admin configures the mapping here once, and a handler
/// resolves it at request time -- "Event: SalesInvoicePosted / Debit: Customer Receivable Account /
/// Credit: Sales Revenue Account", the spec's own literal example. <see cref="DebitAccountId"/> and
/// <see cref="CreditAccountId"/> are named generically (not "Receivable"/"Revenue") so the same shape
/// serves every event -- for <see cref="PostingRuleEvents.PurchaseInvoicePosted"/> the debit side is
/// the expense account and the credit side is the payable account. A caller may still override either
/// side explicitly per transaction; the rule is only consulted when the caller leaves an account
/// unspecified (see <c>CreateSalesInvoiceCommandHandler</c>), so nothing already relying on explicit
/// accounts changes behavior. Spec §84's Posting Profiles (a further mapping by Customer Group/Item
/// Category/Tax Code/Payment Method, so the same event can resolve to different accounts depending on
/// the transaction) is a deliberate follow-up, not this slice -- see this entity's own "not part of
/// this slice" note in PROGRESS.md.</summary>
public sealed class PostingRule : AuditableEntity
{
    public string Event { get; private set; } = null!;

    public Guid? DebitAccountId { get; private set; }

    public Guid? CreditAccountId { get; private set; }

    public Guid? TaxAccountId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private PostingRule()
    {
    }

    public static PostingRule Create(string @event, Guid? debitAccountId, Guid? creditAccountId, Guid? taxAccountId)
    {
        if (string.IsNullOrWhiteSpace(@event))
            throw new ArgumentException("Event is required.", nameof(@event));

        if (!PostingRuleEvents.All.Contains(@event))
            throw new ArgumentException($"'{@event}' is not a recognized posting rule event.", nameof(@event));

        var rule = new PostingRule { Event = @event };
        rule.SetAccounts(debitAccountId, creditAccountId, taxAccountId);
        return rule;
    }

    /// <summary>Changes the mapping -- one row per event exists for the life of the system (see
    /// <see cref="Event"/>'s own unique index), edited in place rather than superseded by a new row,
    /// unlike this codebase's other "revise by creating a new version" reference data.</summary>
    public void SetAccounts(Guid? debitAccountId, Guid? creditAccountId, Guid? taxAccountId)
    {
        if (debitAccountId is null && creditAccountId is null && taxAccountId is null)
            throw new ArgumentException("A posting rule must configure at least one account.", nameof(debitAccountId));

        DebitAccountId = debitAccountId;
        CreditAccountId = creditAccountId;
        TaxAccountId = taxAccountId;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
