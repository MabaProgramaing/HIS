namespace GreenLand.Application.Features.Hr.Candidates.DTOs;

public sealed record CandidateEducationDto(
    Guid Id, Guid CandidateId, string Institution, string Degree, string? FieldOfStudy, int? StartYear, int? EndYear, string? GradeOrGpa);
