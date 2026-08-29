namespace GreenLand.Domain.Entities.Hr;

/// <summary>Record categories a <see cref="RecordRetentionPolicy"/> can be configured for (spec §52).
/// Deliberately limited to categories this codebase can already identify a real record set for --
/// not an open-ended free-text category, since a typo'd category would silently never match anything.</summary>
public enum RecordRetentionCategory
{
    EmployeeFile = 1,
    PayrollRecords = 2,
    DisciplinaryRecords = 3,
    CredentialingRecords = 4,
    AttendanceRecords = 5,
    RecruitmentRecords = 6,
}
