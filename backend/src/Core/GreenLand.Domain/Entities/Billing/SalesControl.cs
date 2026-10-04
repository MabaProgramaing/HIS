using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>What happens when a sales document breaks a sales control (spec §124-125).</summary>
public enum SalesControlAction
{
    /// <summary>Let the document through; the breaches are shown, not stopped.</summary>
    Warn = 1,

    /// <summary>Refuse the document unless someone holding the override permission lets it through.</summary>
    Block = 2,

    /// <summary>Refuse it until the sales control approval workflow approves it (spec §125 "Require Manager Approval").</summary>
    RequireApproval = 3,
}

/// <summary>The sales documents controls are checked on: orders at submission/confirmation, invoices at posting.</summary>
public enum SalesControlDocumentType
{
    SalesOrder = 1,
    SalesInvoice = 2,
}

public enum SalesControlApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,

    /// <summary>A user with the override permission let the document through; kept so every breach that passed is on file.</summary>
    Overridden = 4,
}

/// <summary>
/// The system-wide sales controls (spec §124-125): the floor on gross margin, the ceiling on discounts (any discount, and
/// a lower one for discounts typed in by hand rather than coming from a configured rule), and whether a loss-making sale
/// needs sign-off. One row, edited in place like <see cref="CreditControlPolicy"/>; with no row nothing is enforced,
/// which is how sales behaved before controls existed. Minimum prices and restricted items are per item
/// (<see cref="ItemSalesControl"/>).
/// </summary>
public sealed class SalesControlPolicy : AuditableEntity
{
    /// <summary>Gross margin below this percentage of net sales is a breach (spec §125 "Gross Margin &lt; 10%"); null for no floor.</summary>
    public decimal? MinimumMarginPercent { get; private set; }

    /// <summary>A discount above this percentage of the gross amount -- on a line, or across the document -- is a breach; null for no ceiling.</summary>
    public decimal? MaximumDiscountPercent { get; private set; }

    /// <summary>The same test for the discount entered by hand alone (rule-based discounts were agreed when the rule was set up).</summary>
    public decimal? ManualDiscountApprovalPercent { get; private set; }

    /// <summary>Whether selling below cost is a breach whatever the margin floor (spec §124 "Approval for Loss-making Sales").</summary>
    public bool FlagLossMakingSales { get; private set; }

    public SalesControlAction Action { get; private set; }

    private SalesControlPolicy()
    {
    }

    public static SalesControlPolicy Create(
        decimal? minimumMarginPercent, decimal? maximumDiscountPercent, decimal? manualDiscountApprovalPercent, bool flagLossMakingSales, SalesControlAction action)
    {
        var policy = new SalesControlPolicy();
        policy.Configure(minimumMarginPercent, maximumDiscountPercent, manualDiscountApprovalPercent, flagLossMakingSales, action);
        return policy;
    }

    public void Configure(
        decimal? minimumMarginPercent, decimal? maximumDiscountPercent, decimal? manualDiscountApprovalPercent, bool flagLossMakingSales, SalesControlAction action)
    {
        if (minimumMarginPercent is < -100m or > 100m)
            throw new ArgumentOutOfRangeException(nameof(minimumMarginPercent), "The margin floor must be a percentage between -100 and 100.");

        if (maximumDiscountPercent is < 0m or > 100m)
            throw new ArgumentOutOfRangeException(nameof(maximumDiscountPercent), "The discount ceiling must be a percentage between 0 and 100.");

        if (manualDiscountApprovalPercent is < 0m or > 100m)
            throw new ArgumentOutOfRangeException(nameof(manualDiscountApprovalPercent), "The manual discount threshold must be a percentage between 0 and 100.");

        if (!Enum.IsDefined(action))
            throw new ArgumentException("Sales control action must be a recognized value.", nameof(action));

        MinimumMarginPercent = minimumMarginPercent;
        MaximumDiscountPercent = maximumDiscountPercent;
        ManualDiscountApprovalPercent = manualDiscountApprovalPercent;
        FlagLossMakingSales = flagLossMakingSales;
        Action = action;
    }
}

/// <summary>
/// Sales controls for one Inventory item (spec §124): the lowest price it may be sold at, in the base currency, and
/// whether it is a restricted item whose every sale needs sign-off. Billing-owned so Inventory's item master is untouched.
/// </summary>
public sealed class ItemSalesControl : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public decimal? MinimumPrice { get; private set; }

    public bool IsRestricted { get; private set; }

    private ItemSalesControl()
    {
    }

    public static ItemSalesControl Create(Guid itemId, decimal? minimumPrice, bool isRestricted)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        var control = new ItemSalesControl { ItemId = itemId };
        control.Configure(minimumPrice, isRestricted);
        return control;
    }

    public void Configure(decimal? minimumPrice, bool isRestricted)
    {
        if (minimumPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumPrice), "A minimum price cannot be negative.");

        MinimumPrice = minimumPrice;
        IsRestricted = isRestricted;
    }
}

/// <summary>
/// One document's permission to go ahead despite its sales-control breaches -- approved through the workflow or granted on
/// the spot by an override. It covers the breaches as they stood (<see cref="BreachSignature"/>): change the prices,
/// discounts or quantities so the document breaks the controls differently and a fresh approval is needed, because the
/// approver agreed to specific terms, not open-ended ones.
/// </summary>
public sealed class SalesControlApproval : AuditableEntity
{
    public SalesControlDocumentType DocumentType { get; private set; }

    public Guid DocumentId { get; private set; }

    public string DocumentNumber { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public decimal DocumentAmount { get; private set; }

    /// <summary>The breaches in words, as the approver saw them.</summary>
    public string Breaches { get; private set; } = null!;

    /// <summary>A stable fingerprint of the breaches; an approval covers the document only while it breaks the controls the same way.</summary>
    public string BreachSignature { get; private set; } = null!;

    public SalesControlApprovalStatus Status { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionReason { get; private set; }

    public Guid? WorkflowInstanceId { get; private set; }

    private SalesControlApproval()
    {
    }

    public static SalesControlApproval Request(
        SalesControlDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        string breaches, string breachSignature, Guid? requestedByUserId, DateTimeOffset requestedAt)
    {
        var approval = Build(documentType, documentId, documentNumber, customerId, documentAmount, breaches, breachSignature,
            requestedByUserId, requestedAt, SalesControlApprovalStatus.Pending);

        approval.AddDomainEvent(new Events.Billing.SalesControlApprovalRequestedDomainEvent(
            approval.Id, documentType, documentId, approval.DocumentNumber, customerId, documentAmount, approval.Breaches));

        return approval;
    }

    public static SalesControlApproval Override(
        SalesControlDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        string breaches, string breachSignature, Guid? userId, DateTimeOffset at)
    {
        var approval = Build(documentType, documentId, documentNumber, customerId, documentAmount, breaches, breachSignature,
            userId, at, SalesControlApprovalStatus.Overridden);
        approval.DecidedAt = at;
        return approval;
    }

    public void AttachWorkflow(Guid workflowInstanceId)
    {
        if (Status != SalesControlApprovalStatus.Pending)
            throw new InvalidOperationException($"Cannot route a {Status} sales control approval to a workflow.");

        WorkflowInstanceId = workflowInstanceId;
    }

    public void Approve(DateTimeOffset at, string? reason = null) => Decide(SalesControlApprovalStatus.Approved, at, reason);

    public void Reject(DateTimeOffset at, string? reason = null) => Decide(SalesControlApprovalStatus.Rejected, at, reason);

    public bool Covers(string breachSignature) =>
        Status is SalesControlApprovalStatus.Approved or SalesControlApprovalStatus.Overridden && BreachSignature == breachSignature;

    private void Decide(SalesControlApprovalStatus outcome, DateTimeOffset at, string? reason)
    {
        if (Status != SalesControlApprovalStatus.Pending)
            throw new InvalidOperationException($"This sales control approval was already {Status}.");

        Status = outcome;
        DecidedAt = at;
        DecisionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    private static SalesControlApproval Build(
        SalesControlDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        string breaches, string breachSignature, Guid? userId, DateTimeOffset at, SalesControlApprovalStatus status)
    {
        if (!Enum.IsDefined(documentType))
            throw new ArgumentException("Document type must be a recognized value.", nameof(documentType));

        if (documentId == Guid.Empty)
            throw new ArgumentException("Document is required.", nameof(documentId));

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (string.IsNullOrWhiteSpace(documentNumber))
            throw new ArgumentException("Document number is required.", nameof(documentNumber));

        if (string.IsNullOrWhiteSpace(breaches) || string.IsNullOrWhiteSpace(breachSignature))
            throw new ArgumentException("An approval is only ever for a document that breaks a control.", nameof(breaches));

        return new SalesControlApproval
        {
            DocumentType = documentType,
            DocumentId = documentId,
            DocumentNumber = documentNumber.Trim(),
            CustomerId = customerId,
            DocumentAmount = documentAmount,
            Breaches = breaches.Trim(),
            BreachSignature = breachSignature,
            RequestedByUserId = userId,
            RequestedAt = at,
            Status = status,
        };
    }
}
