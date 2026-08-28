namespace GreenLand.Application.Features.Hr.Competencies.DTOs;

public sealed record CompetencyAssessmentDto(
    Guid Id, Guid EmployeeId, Guid CompetencyId, string CompetencyName, Guid AssessorId, string AssessorName,
    DateOnly AssessmentDate, string? AssessmentMethod, decimal? Score, string Result, string Level, string? Evidence,
    DateOnly? ExpiryDate, DateOnly? ReassessmentDate);
