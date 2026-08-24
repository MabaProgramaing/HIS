namespace GreenLand.Application.Features.Hr.Candidates.DTOs;

public sealed record CandidateEmploymentHistoryDto(
    Guid Id, Guid CandidateId, string EmployerName, string JobTitle, DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? Responsibilities);
