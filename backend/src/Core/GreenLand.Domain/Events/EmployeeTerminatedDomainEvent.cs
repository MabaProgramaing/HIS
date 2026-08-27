using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Events;

/// <summary>
/// Fired by <see cref="Employee.ChangeStatus"/> only on the transition that actually lands on
/// <see cref="EmploymentStatus.Terminated"/> from a non-Terminated status -- never on a no-op
/// re-set of an already-terminated employee.
/// </summary>
public sealed class EmployeeTerminatedDomainEvent(Guid employeeId, EmploymentStatus previousStatus) : IDomainEvent
{
    public Guid EmployeeId { get; } = employeeId;

    public EmploymentStatus PreviousStatus { get; } = previousStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
