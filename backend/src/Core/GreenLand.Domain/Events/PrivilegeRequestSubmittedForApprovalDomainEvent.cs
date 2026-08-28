using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>Raised by <c>PrivilegeRequest.SubmitForApproval()</c> so the shared workflow platform can start
/// routing the request's 5-stage governance chain (spec §11.3) -- see
/// <c>Features/Workflow/Integration/HrPrivilege/StartPrivilegeApprovalWorkflowHandler</c>.</summary>
public sealed class PrivilegeRequestSubmittedForApprovalDomainEvent(Guid privilegeRequestId, Guid employeeId) : IDomainEvent
{
    public Guid PrivilegeRequestId { get; } = privilegeRequestId;

    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
