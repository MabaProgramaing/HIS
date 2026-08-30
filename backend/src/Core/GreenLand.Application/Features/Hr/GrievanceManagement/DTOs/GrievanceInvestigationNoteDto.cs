using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;

public sealed record GrievanceInvestigationNoteDto(
    Guid Id,
    Guid GrievanceId,
    string Note,
    string RecordedBy,
    DateTimeOffset RecordedAt,
    DateTimeOffset CreatedAt)
{
    /// <summary>Masked using the parent <see cref="Grievance.ConfidentialityLevel"/>, not a field of its
    /// own -- an investigation note has no independent classification, per
    /// <see cref="GrievanceDto.RestrictedPermissionCode"/>'s own doc comment.</summary>
    public GrievanceInvestigationNoteDto WithNoteMasked() => this with
    {
        Note = "[Redacted -- requires hr:grievances:restricted:read]"
    };
}
