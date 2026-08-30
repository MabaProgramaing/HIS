using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>Raised by <c>AttendanceAdjustmentRequest.Create()</c> -- the request has no separate draft/submit
/// step, so it lands Pending immediately -- so the shared workflow platform can start routing the request's
/// Manager/HR approval chain. See <c>Features/Workflow/Integration/HrAttendanceAdjustment/StartAttendanceAdjustmentApprovalWorkflowHandler</c>.</summary>
public sealed class AttendanceAdjustmentRequestSubmittedDomainEvent(Guid attendanceAdjustmentRequestId, Guid employeeId) : IDomainEvent
{
    public Guid AttendanceAdjustmentRequestId { get; } = attendanceAdjustmentRequestId;

    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
