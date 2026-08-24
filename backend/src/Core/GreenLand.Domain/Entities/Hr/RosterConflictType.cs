namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §40's conflict categories -- Training Conflict and Leave Conflict are deliberately not
/// modeled yet since no Training or Leave module exists in this build (later phases).</summary>
public enum RosterConflictType
{
    Understaffing = 1,
    Overstaffing = 2,
    MissingRequiredSkill = 3,
    InvalidCredential = 4,
    ExpiredCompetency = 5,
    DoubleBooking = 6,
    RestViolation = 7,
    ExcessiveOvertime = 8,
    MaxConsecutiveShiftViolation = 9
}
