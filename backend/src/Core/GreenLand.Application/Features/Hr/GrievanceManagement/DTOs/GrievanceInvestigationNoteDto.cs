namespace GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;

public sealed record GrievanceInvestigationNoteDto(
    Guid Id,
    Guid GrievanceId,
    string Note,
    string RecordedBy,
    DateTimeOffset RecordedAt,
    DateTimeOffset CreatedAt);
