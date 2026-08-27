namespace GreenLand.Application.Features.Hr.Surveys.DTOs;

/// <summary>
/// Per-question aggregates only -- <see cref="AverageRating"/>/<see cref="YesCount"/>/<see cref="NoCount"/>/
/// <see cref="AnswerCount"/> never reveal which respondent gave which answer, so this is safe to return
/// for an anonymous survey (unlike <see cref="SurveyIndividualResponseDto"/>, which never is).
/// </summary>
public sealed record SurveyQuestionResultDto(
    Guid QuestionId, string Text, string QuestionType, int AnswerCount, double? AverageRating, int? YesCount, int? NoCount);

public sealed record SurveyIndividualAnswerDto(Guid QuestionId, string QuestionText, string? AnswerText, int? AnswerRating);

/// <summary>Only ever populated by GetSurveyResultsQueryHandler when the survey is NOT anonymous -- see
/// that handler's own guard for the actual enforcement.</summary>
public sealed record SurveyIndividualResponseDto(
    Guid ResponseId, Guid? RespondingEmployeeId, string? RespondingEmployeeName, DateTimeOffset SubmittedAt,
    IReadOnlyList<SurveyIndividualAnswerDto> Answers);

public sealed record SurveyResultsDto(
    Guid SurveyId,
    string Title,
    bool IsAnonymous,
    int TotalResponses,
    IReadOnlyList<SurveyQuestionResultDto> QuestionResults,
    IReadOnlyList<SurveyIndividualResponseDto>? IndividualResponses);
