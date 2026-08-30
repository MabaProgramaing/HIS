namespace GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;

public sealed record OccupationalHealthAssessmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string AssessmentType,
    DateOnly ScheduledDate,
    string? Notes,
    string Status,
    string? ConductedBy,
    string? FitnessStatus,
    string? RestrictionDetails,
    DateOnly? RestrictionStartDate,
    DateOnly? RestrictionEndDate,
    DateOnly? NextAssessmentDueDate,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt)
{
    private const string RedactedPlaceholder = "[Redacted -- requires hr:occupational-health:details:read]";

    /// <summary>Permission required to read this assessment's free-text detail fields (Notes,
    /// RestrictionDetails, CancellationReason) -- a separate tier from the blanket
    /// <c>hr:occupational-health:read</c> this DTO's queries are otherwise gated on, the same "own
    /// permission tier for a sensitive sub-area" precedent <c>DisciplinaryCaseDto.CaseNotesPermissionCode</c>
    /// already established. Spec §82: "HR may only need Fit for Work = Yes/No/Restricted instead of complete
    /// clinical details" -- <see cref="FitnessStatus"/> and the restriction date range stay visible at the
    /// base tier; only the free-text "why" is restricted.</summary>
    public const string DetailsPermissionCode = "hr:occupational-health:details:read";

    /// <summary>Returns a copy with the assessment's free-text detail fields redacted -- applied after the
    /// query already ran, the same read-time transform <c>DisciplinaryCaseDto.WithCaseNotesMasked</c>
    /// established. A null field stays null (nothing to redact); a populated field is replaced with a
    /// placeholder rather than blanked silently, so a masked caller can tell a detail was recorded without
    /// seeing its content.</summary>
    public OccupationalHealthAssessmentDto WithDetailsMasked() => this with
    {
        Notes = Notes is null ? null : RedactedPlaceholder,
        RestrictionDetails = RestrictionDetails is null ? null : RedactedPlaceholder,
        CancellationReason = CancellationReason is null ? null : RedactedPlaceholder
    };
}
