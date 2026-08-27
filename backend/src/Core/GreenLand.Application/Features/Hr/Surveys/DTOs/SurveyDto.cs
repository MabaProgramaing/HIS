namespace GreenLand.Application.Features.Hr.Surveys.DTOs;

public sealed record SurveyDto(
    Guid Id, string Title, string SurveyType, bool IsAnonymous, string Status, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, DateTimeOffset CreatedAt);

public sealed record SurveyQuestionDto(Guid Id, Guid SurveyId, string Text, string QuestionType, int DisplayOrder);

public sealed record SurveyDetailDto(SurveyDto Survey, IReadOnlyList<SurveyQuestionDto> Questions);
