namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

public sealed record DisciplinaryCaseDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string ReportedBy,
    DateOnly IncidentDate,
    string Description,
    string Severity,
    Guid? InvestigatorId,
    string? InvestigatorName,
    string Status,
    DateOnly? HearingDate,
    string? HearingNotes,
    string? DecisionSummary,
    DateOnly? DecisionDate,
    DateTimeOffset? ClosedAt,
    string? ClosureNotes,
    DateTimeOffset CreatedAt)
{
    private const string RedactedPlaceholder = "[Redacted -- requires hr:disciplinary:case-notes:read]";

    /// <summary>Permission required to read the free-text notes on a disciplinary case (Description,
    /// HearingNotes, DecisionSummary, ClosureNotes; spec §204 case notes security) -- a separate tier from
    /// the blanket <c>hr:disciplinary:read</c> this DTO's queries are otherwise gated on, the same "own
    /// permission tier for a sensitive sub-area" precedent <c>EmployeeDto.PiiPermissionCode</c> already
    /// established.</summary>
    public const string CaseNotesPermissionCode = "hr:disciplinary:case-notes:read";

    /// <summary>Returns a copy with the case's free-text notes redacted -- applied after the query already
    /// ran, the same read-time transform <see cref="Employees.DTOs.EmployeeDto.WithPiiMasked"/> established.
    /// A null field stays null (nothing to redact); a populated field is replaced with a placeholder rather
    /// than blanked silently, so a masked caller can tell notes exist without seeing their content.</summary>
    public DisciplinaryCaseDto WithCaseNotesMasked() => this with
    {
        Description = RedactedPlaceholder,
        HearingNotes = HearingNotes is null ? null : RedactedPlaceholder,
        DecisionSummary = DecisionSummary is null ? null : RedactedPlaceholder,
        ClosureNotes = ClosureNotes is null ? null : RedactedPlaceholder
    };
}
