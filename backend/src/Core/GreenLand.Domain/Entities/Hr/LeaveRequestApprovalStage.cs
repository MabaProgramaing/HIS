namespace GreenLand.Domain.Entities.Hr;

/// <summary>Same fixed 2-stage shape as <see cref="AttendanceAdjustmentStage"/>; a <see cref="LeaveRequest"/>
/// whose matched <see cref="LeavePolicy.RequiresHrApproval"/> is false never advances past
/// <see cref="ManagerReview"/> -- it goes straight to Approved from there instead.</summary>
public enum LeaveRequestApprovalStage
{
    ManagerReview = 1,
    HrReview = 2
}
