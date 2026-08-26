using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PrivilegeSuspendedDomainEvent(Guid privilegeHistoryId, Guid employeeId, Guid clinicalPrivilegeId) : IDomainEvent
{
    public Guid PrivilegeHistoryId { get; } = privilegeHistoryId;

    public Guid EmployeeId { get; } = employeeId;

    public Guid ClinicalPrivilegeId { get; } = clinicalPrivilegeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
