using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class EmployeeCreatedDomainEvent(
    Guid employeeId, string employeeNumber, Guid positionId, DateOnly hireDate) : IDomainEvent
{
    public Guid EmployeeId { get; } = employeeId;

    public string EmployeeNumber { get; } = employeeNumber;

    public Guid PositionId { get; } = positionId;

    public DateOnly HireDate { get; } = hireDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
