using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PayrollRunSubmittedForApprovalDomainEvent(Guid payrollRunId, Guid? facilityId) : IDomainEvent
{
    public Guid PayrollRunId { get; } = payrollRunId;

    public Guid? FacilityId { get; } = facilityId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
