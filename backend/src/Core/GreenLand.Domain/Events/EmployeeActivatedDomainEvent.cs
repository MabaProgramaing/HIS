using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class EmployeeActivatedDomainEvent(Guid employeeId) : IDomainEvent
{
    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
