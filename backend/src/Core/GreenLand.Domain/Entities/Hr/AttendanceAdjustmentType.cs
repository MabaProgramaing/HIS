namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §35's supported attendance adjustment request kinds.</summary>
public enum AttendanceAdjustmentType
{
    MissingPunchCorrection = 1,
    TimeCorrection = 2,
    ManualAddition = 3
}
