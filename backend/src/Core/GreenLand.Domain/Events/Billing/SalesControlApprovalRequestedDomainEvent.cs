using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Events.Billing;

/// <summary>The approval seam for sales-control breaches (spec §124-125): raised when someone asks for a document that
/// sells below the minimum price or margin, above the discount ceiling, at a loss or a restricted item to go ahead.</summary>
public sealed class SalesControlApprovalRequestedDomainEvent(
    Guid approvalId, SalesControlDocumentType documentType, Guid documentId, string documentNumber, Guid customerId, decimal documentAmount, string breaches)
    : IDomainEvent
{
    public Guid ApprovalId { get; } = approvalId;

    public SalesControlDocumentType DocumentType { get; } = documentType;

    public Guid DocumentId { get; } = documentId;

    public string DocumentNumber { get; } = documentNumber;

    public Guid CustomerId { get; } = customerId;

    public decimal DocumentAmount { get; } = documentAmount;

    public string Breaches { get; } = breaches;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
