using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class CompensationChangeRequestSubmittedDomainEvent(Guid compensationChangeRequestId, Guid employeeId) : IDomainEvent
{
    public Guid CompensationChangeRequestId { get; } = compensationChangeRequestId;

    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
