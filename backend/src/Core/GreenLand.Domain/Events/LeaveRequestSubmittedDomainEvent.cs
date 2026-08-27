using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class LeaveRequestSubmittedDomainEvent(Guid leaveRequestId, Guid employeeId) : IDomainEvent
{
    public Guid LeaveRequestId { get; } = leaveRequestId;

    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
