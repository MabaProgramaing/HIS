namespace GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;

public sealed record GrievanceDto(
    Guid Id,
    Guid? EmployeeId,
    string? EmployeeName,
    bool IsAnonymous,
    Guid? AgainstEmployeeId,
    string? AgainstEmployeeName,
    string Category,
    string Description,
    DateOnly FiledDate,
    string ConfidentialityLevel,
    Guid? InvestigatorId,
    string? InvestigatorName,
    DateOnly? SlaDueDate,
    string Status,
    string? EscalationReason,
    DateTimeOffset? EscalatedAt,
    string? ResolutionOutcome,
    string? ResolutionNotes,
    DateTimeOffset? ResolvedAt,
    string? DismissalReason,
    DateTimeOffset? DismissedAt,
    bool IsAppealed,
    string? AppealReason,
    DateTimeOffset? AppealFiledAt,
    string? AppealOutcome,
    DateTimeOffset? AppealResolvedAt,
    DateTimeOffset CreatedAt)
{
    private const string RedactedPlaceholder = "[Redacted -- requires hr:grievances:restricted:read]";

    /// <summary>Permission required to read the free-text fields and investigation notes on a grievance
    /// classified <c>ConfidentialityLevel.Restricted</c> -- a separate tier from the blanket
    /// <c>hr:grievances:read</c> this DTO's queries are otherwise gated on, mirroring
    /// <c>DisciplinaryCaseDto.CaseNotesPermissionCode</c>'s "own permission tier for a sensitive sub-area"
    /// precedent. A grievance classified Public/Internal/Confidential stays accessible to anyone holding the
    /// base read permission -- only Restricted triggers this, the same threshold
    /// <c>EmployeeDocumentDto.RestrictedPermissionCode</c> already established for documents.</summary>
    public const string RestrictedPermissionCode = "hr:grievances:restricted:read";

    /// <summary>Returns a copy with every free-text narrative field redacted -- applied after the query
    /// already ran, the same read-time transform <see cref="DisciplinaryManagement.DTOs.DisciplinaryCaseDto.WithCaseNotesMasked"/>
    /// established. A null field stays null (nothing to redact); a populated field is replaced with a
    /// placeholder rather than blanked silently, so a masked caller can tell content exists without seeing it.</summary>
    public GrievanceDto WithSensitiveFieldsMasked() => this with
    {
        Description = RedactedPlaceholder,
        EscalationReason = EscalationReason is null ? null : RedactedPlaceholder,
        ResolutionOutcome = ResolutionOutcome is null ? null : RedactedPlaceholder,
        ResolutionNotes = ResolutionNotes is null ? null : RedactedPlaceholder,
        DismissalReason = DismissalReason is null ? null : RedactedPlaceholder,
        AppealReason = AppealReason is null ? null : RedactedPlaceholder,
        AppealOutcome = AppealOutcome is null ? null : RedactedPlaceholder
    };
}
