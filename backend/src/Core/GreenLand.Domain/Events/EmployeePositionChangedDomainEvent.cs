using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>
/// Fired by <see cref="Entities.Hr.Employee.AssignTo"/> whenever <c>CurrentPositionId</c> actually
/// changes value -- purely a technical "this field changed" signal. Raised for both a plain
/// transfer and a promotion (both call <c>AssignTo</c>); see <see cref="EmployeeTransferredDomainEvent"/>
/// for the business-semantic event a real Transfer specifically also raises.
/// </summary>
public sealed class EmployeePositionChangedDomainEvent(Guid employeeId, Guid oldPositionId, Guid newPositionId) : IDomainEvent
{
    public Guid EmployeeId { get; } = employeeId;

    public Guid OldPositionId { get; } = oldPositionId;

    public Guid NewPositionId { get; } = newPositionId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
