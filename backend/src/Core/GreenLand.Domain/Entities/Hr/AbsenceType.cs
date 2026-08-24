namespace GreenLand.Domain.Entities.Hr;

/// <summary>How one day of an employee's <see cref="AttendanceRecord.IsAbsent"/> is classified (spec §49).</summary>
public enum AbsenceType
{
    ApprovedLeave = 1,
    SickLeaveUnconfirmed = 2,
    UnauthorizedAbsence = 3,
    NoShow = 4,
    RosterAbsence = 5,
    PartialAbsence = 6
}
