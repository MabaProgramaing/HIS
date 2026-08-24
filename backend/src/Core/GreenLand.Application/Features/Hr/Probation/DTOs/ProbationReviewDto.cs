namespace GreenLand.Application.Features.Hr.Probation.DTOs;

public sealed record ProbationReviewDto(
    Guid Id,
    string ReviewType,
    DateOnly ReviewDate,
    Guid ReviewerId,
    string ReviewerName,
    int? Rating,
    string? Notes,
    string? Outcome,
    DateTimeOffset CreatedAt);
