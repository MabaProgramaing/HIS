using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>
/// The business-semantic counterpart to <see cref="EmployeePositionChangedDomainEvent"/> -- raised
/// only by <see cref="Entities.Hr.Employee.Transfer"/>, the wrapper <c>TransferEmployeeCommandHandler</c>
/// calls instead of the plain <c>AssignTo</c> that <c>PromoteEmployeeCommandHandler</c> uses. Always
/// raised on a real transfer (even one that only changes manager/FTE without a position change),
/// unlike <see cref="EmployeePositionChangedDomainEvent"/> which only fires when the position value itself changed.
/// </summary>
public sealed class EmployeeTransferredDomainEvent(
    Guid employeeId, Guid oldPositionId, Guid newPositionId, Guid? oldManagerId, Guid? newManagerId) : IDomainEvent
{
    public Guid EmployeeId { get; } = employeeId;

    public Guid OldPositionId { get; } = oldPositionId;

    public Guid NewPositionId { get; } = newPositionId;

    public Guid? OldManagerId { get; } = oldManagerId;

    public Guid? NewManagerId { get; } = newManagerId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
