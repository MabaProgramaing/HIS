namespace GreenLand.Application.Features.Hr.Competencies.DTOs;

public sealed record EmployeeCompetencyDto(
    Guid Id, Guid EmployeeId, Guid CompetencyId, string CompetencyName, string CompetencyType, string Status,
    DateTimeOffset? LastAssessedAt, DateOnly? ExpiryDate, DateOnly? ReassessmentDate);
