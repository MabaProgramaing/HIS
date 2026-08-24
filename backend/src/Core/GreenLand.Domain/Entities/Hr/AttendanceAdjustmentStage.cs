namespace GreenLand.Domain.Entities.Hr;

/// <summary>Sequential approval chain for an <see cref="AttendanceAdjustmentRequest"/> (spec §35): Manager Approval → HR Approval.</summary>
public enum AttendanceAdjustmentStage
{
    ManagerReview = 1,
    HrReview = 2
}
