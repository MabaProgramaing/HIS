using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>What happens when a sales order or invoice would take a customer past their credit limit (spec §13).</summary>
public enum CreditLimitAction
{
    /// <summary>Let the document through; the breach is shown, not stopped.</summary>
    Warn = 1,

    /// <summary>Refuse the document unless someone holding the override permission lets it through.</summary>
    Block = 2,

    /// <summary>Refuse it until an approval workflow approves this document's credit.</summary>
    RequireApproval = 3,
}

/// <summary>The documents credit is checked on. Sales orders at submission/confirmation, invoices at posting.</summary>
public enum CreditDocumentType
{
    SalesOrder = 1,
    SalesInvoice = 2,
}

public enum CreditLimitApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,

    /// <summary>No approval was asked for: a user with the override permission let the document through.
    /// Recorded as a row of its own so every breach that got past the limit is on file with who allowed it.</summary>
    Overridden = 4,

    /// <summary>The customer's policy is Warn and the document went through over the limit. Recorded so a Warn breach
    /// is on file the same way an override is, instead of living only in the preview a user saw once.</summary>
    Warned = 5,
}

/// <summary>
/// The system-wide credit policy (spec §13): which <see cref="CreditLimitAction"/> applies to customers that do not
/// carry their own. One row, edited in place like <see cref="DiscountCalculationPolicy"/>; with no row the
/// system blocks, which is what posting an invoice did before this policy existed.
/// </summary>
public sealed class CreditControlPolicy : AuditableEntity
{
    public const CreditLimitAction DefaultAction = CreditLimitAction.Block;

    public CreditLimitAction LimitAction { get; private set; }

    private CreditControlPolicy()
    {
    }

    public static CreditControlPolicy Create(CreditLimitAction limitAction)
    {
        var policy = new CreditControlPolicy();
        policy.Configure(limitAction);
        return policy;
    }

    public void Configure(CreditLimitAction limitAction)
    {
        if (!Enum.IsDefined(limitAction))
            throw new ArgumentException("Credit limit action must be a recognized value.", nameof(limitAction));

        LimitAction = limitAction;
    }
}

/// <summary>
/// One document's permission to exceed its customer's credit limit, requested through the approval workflow
/// or granted on the spot by an override (spec §13 "Require Approval", "Allow override"). It covers the
/// document for the amount it was granted at -- a document that grows past that needs a fresh approval,
/// because the approver agreed to a specific exposure, not an open-ended one.
/// </summary>
public sealed class CreditLimitApproval : AuditableEntity
{
    public CreditDocumentType DocumentType { get; private set; }

    public Guid DocumentId { get; private set; }

    public string DocumentNumber { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public decimal DocumentAmount { get; private set; }

    /// <summary>The customer's exposure without this document, when it was asked for -- what the approver saw.</summary>
    public decimal ExposureAtRequest { get; private set; }

    public decimal CreditLimitAtRequest { get; private set; }

    public CreditLimitApprovalStatus Status { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionReason { get; private set; }

    public Guid? WorkflowInstanceId { get; private set; }

    public decimal ExcessAmount => Math.Max(0m, ExposureAtRequest + DocumentAmount - CreditLimitAtRequest);

    private CreditLimitApproval()
    {
    }

    public static CreditLimitApproval Request(
        CreditDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        decimal exposureAtRequest, decimal creditLimitAtRequest, Guid? requestedByUserId, DateTimeOffset requestedAt)
    {
        var approval = Build(documentType, documentId, documentNumber, customerId, documentAmount, exposureAtRequest,
            creditLimitAtRequest, requestedByUserId, requestedAt, CreditLimitApprovalStatus.Pending);

        approval.AddDomainEvent(new CreditLimitApprovalRequestedDomainEvent(
            approval.Id, documentType, documentId, documentNumber, customerId, documentAmount, approval.ExcessAmount));

        return approval;
    }

    public static CreditLimitApproval Override(
        CreditDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        decimal exposureAtRequest, decimal creditLimitAtRequest, Guid? userId, DateTimeOffset at)
    {
        var approval = Build(documentType, documentId, documentNumber, customerId, documentAmount, exposureAtRequest,
            creditLimitAtRequest, userId, at, CreditLimitApprovalStatus.Overridden);
        approval.DecidedAt = at;
        return approval;
    }

    /// <summary>A record that a document went through over the limit under a Warn policy -- nobody had to allow it.</summary>
    public static CreditLimitApproval Warned(
        CreditDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        decimal exposureAtRequest, decimal creditLimitAtRequest, Guid? userId, DateTimeOffset at)
    {
        var approval = Build(documentType, documentId, documentNumber, customerId, documentAmount, exposureAtRequest,
            creditLimitAtRequest, userId, at, CreditLimitApprovalStatus.Warned);
        approval.DecidedAt = at;
        return approval;
    }

    public void AttachWorkflow(Guid workflowInstanceId)
    {
        if (Status != CreditLimitApprovalStatus.Pending)
            throw new InvalidOperationException($"Cannot route a {Status} credit approval to a workflow.");

        WorkflowInstanceId = workflowInstanceId;
    }

    public void Approve(DateTimeOffset at, string? reason = null) => Decide(CreditLimitApprovalStatus.Approved, at, reason);

    public void Reject(DateTimeOffset at, string? reason = null) => Decide(CreditLimitApprovalStatus.Rejected, at, reason);

    /// <summary>Whether this lets the document through at <paramref name="amount"/>.</summary>
    public bool Covers(decimal amount) =>
        Status is CreditLimitApprovalStatus.Approved or CreditLimitApprovalStatus.Overridden && amount <= DocumentAmount;

    private void Decide(CreditLimitApprovalStatus outcome, DateTimeOffset at, string? reason)
    {
        if (Status != CreditLimitApprovalStatus.Pending)
            throw new InvalidOperationException($"This credit approval was already {Status}.");

        Status = outcome;
        DecidedAt = at;
        DecisionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    private static CreditLimitApproval Build(
        CreditDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount,
        decimal exposureAtRequest, decimal creditLimitAtRequest, Guid? userId, DateTimeOffset at, CreditLimitApprovalStatus status)
    {
        if (!Enum.IsDefined(documentType))
            throw new ArgumentException("Document type must be a recognized value.", nameof(documentType));

        if (documentId == Guid.Empty)
            throw new ArgumentException("Document is required.", nameof(documentId));

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (string.IsNullOrWhiteSpace(documentNumber))
            throw new ArgumentException("Document number is required.", nameof(documentNumber));

        if (documentAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(documentAmount), "Only a document with a positive amount can use credit.");

        return new CreditLimitApproval
        {
            DocumentType = documentType,
            DocumentId = documentId,
            DocumentNumber = documentNumber.Trim(),
            CustomerId = customerId,
            DocumentAmount = documentAmount,
            ExposureAtRequest = exposureAtRequest,
            CreditLimitAtRequest = creditLimitAtRequest,
            RequestedByUserId = userId,
            RequestedAt = at,
            Status = status,
        };
    }
}
