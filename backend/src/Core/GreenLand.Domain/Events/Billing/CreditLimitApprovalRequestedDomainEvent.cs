using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Events.Billing;

/// <summary>The approval seam for credit-limit breaches: raised when someone asks for a document to be allowed
/// past its customer's limit, so the shared workflow platform can take the decision (spec §13, §55).</summary>
public sealed class CreditLimitApprovalRequestedDomainEvent(
    Guid approvalId, CreditDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount, decimal excessAmount)
    : IDomainEvent
{
    public Guid ApprovalId { get; } = approvalId;

    public CreditDocumentType DocumentType { get; } = documentType;

    public Guid DocumentId { get; } = documentId;

    public string DocumentNumber { get; } = documentNumber;

    public Guid CustomerId { get; } = customerId;

    public decimal DocumentAmount { get; } = documentAmount;

    public decimal ExcessAmount { get; } = excessAmount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
