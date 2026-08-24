namespace GreenLand.Domain.Entities.Hr;

/// <summary>Same fixed 2-stage shape as <see cref="AttendanceAdjustmentStage"/>/<see cref="LeaveRequestApprovalStage"/>.</summary>
public enum PayrollApprovalStage
{
    HrApproval = 1,
    FinanceApproval = 2
}
