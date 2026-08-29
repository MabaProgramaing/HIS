namespace GreenLand.Application.Features.Hr.RecordRetentionCompliance.DTOs;

/// <summary>One terminated employee's file that has passed its configured retention period and carries no
/// active legal hold -- surfaced for manual compliance review only. Nothing in this codebase auto-deletes or
/// auto-anonymizes a record; the actual disposition decision (archive, anonymize, destroy per a real policy)
/// is a compliance-team action outside this system's scope.</summary>
public sealed record RetentionComplianceRecordDto(
    Guid EmployeeId,
    string EmployeeName,
    DateOnly LastWorkingDate,
    int RetentionYears,
    DateOnly RetentionExpiresOn);
