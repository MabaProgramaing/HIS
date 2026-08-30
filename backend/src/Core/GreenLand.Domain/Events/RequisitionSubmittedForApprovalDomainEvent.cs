using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class RequisitionSubmittedForApprovalDomainEvent(Guid requisitionId, Guid hiringManagerId) : IDomainEvent
{
    public Guid RequisitionId { get; } = requisitionId;

    public Guid HiringManagerId { get; } = hiringManagerId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
