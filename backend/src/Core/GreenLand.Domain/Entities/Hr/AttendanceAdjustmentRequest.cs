using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A request to correct one day's attendance (spec §35) -- missing punch, a wrong time, or a
/// manual addition -- routed through the same sequential-approval-chain shape as
/// <see cref="RecruitmentRequisition"/>/<see cref="PrivilegeRequest"/>, just with a fixed 2-stage chain
/// (Manager → HR) -- routed through the shared workflow platform's "hr-attendance-adjustment-approval"
/// definition (the requesting employee's own direct manager, then the HR Officer role -- the same role
/// Requisition's HR stage uses) when it can resolve both stages' assignees, degrading to HR's own
/// Approve/Reject screens otherwise -- see
/// <c>Features/Workflow/Integration/HrAttendanceAdjustment/StartAttendanceAdjustmentApprovalWorkflowHandler</c>.
/// The requested check-in/out only ever lands on the target <see cref="AttendanceRecord"/> once HR clears
/// it; raw punches are never touched.</summary>
public sealed class AttendanceAdjustmentRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateOnly AttendanceDate { get; private set; }

    public AttendanceAdjustmentType AdjustmentType { get; private set; }

    public DateTimeOffset? RequestedCheckInAt { get; private set; }

    public DateTimeOffset? RequestedCheckOutAt { get; private set; }

    public string Reason { get; private set; } = null!;

    public AttendanceAdjustmentStatus Status { get; private set; }

    public AttendanceAdjustmentStage? CurrentStage { get; private set; }

    private AttendanceAdjustmentRequest()
    {
    }

    public static AttendanceAdjustmentRequest Create(
        Guid employeeId,
        DateOnly attendanceDate,
        AttendanceAdjustmentType adjustmentType,
        DateTimeOffset? requestedCheckInAt,
        DateTimeOffset? requestedCheckOutAt,
        string reason)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        if (requestedCheckInAt is null && requestedCheckOutAt is null)
            throw new ArgumentException("At least one of the requested check-in or check-out time is required.", nameof(requestedCheckInAt));

        var adjustment = new AttendanceAdjustmentRequest
        {
            EmployeeId = employeeId,
            AttendanceDate = attendanceDate,
            AdjustmentType = adjustmentType,
            RequestedCheckInAt = requestedCheckInAt,
            RequestedCheckOutAt = requestedCheckOutAt,
            Reason = reason.Trim(),
            Status = AttendanceAdjustmentStatus.Pending,
            CurrentStage = AttendanceAdjustmentStage.ManagerReview
        };

        adjustment.AddDomainEvent(new Events.AttendanceAdjustmentRequestSubmittedDomainEvent(adjustment.Id, employeeId));

        return adjustment;
    }

    /// <summary>Advances the request to the next approval stage, or to <see cref="AttendanceAdjustmentStatus.Applied"/> once HR clears it.</summary>
    public void AdvanceApproval()
    {
        if (Status != AttendanceAdjustmentStatus.Pending || CurrentStage is null)
            throw new InvalidOperationException("This request is not awaiting approval.");

        if (CurrentStage == AttendanceAdjustmentStage.HrReview)
        {
            Status = AttendanceAdjustmentStatus.Applied;
            CurrentStage = null;
        }
        else
        {
            CurrentStage = AttendanceAdjustmentStage.HrReview;
        }
    }

    public void Reject()
    {
        if (Status != AttendanceAdjustmentStatus.Pending)
            throw new InvalidOperationException("Only a request still awaiting approval can be rejected.");

        Status = AttendanceAdjustmentStatus.Rejected;
        CurrentStage = null;
    }
}
