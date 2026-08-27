using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One answer to one <see cref="SurveyQuestion"/> within a <see cref="SurveyResponse"/> (spec
/// §199). Exactly one of <see cref="AnswerText"/>/<see cref="AnswerRating"/> is populated, matching
/// whichever shape the question's <see cref="SurveyQuestionType"/> calls for.</summary>
public sealed class SurveyAnswer : AuditableEntity
{
    public Guid SurveyResponseId { get; private set; }

    public Guid SurveyQuestionId { get; private set; }

    public string? AnswerText { get; private set; }

    public int? AnswerRating { get; private set; }

    private SurveyAnswer()
    {
    }

    public static SurveyAnswer Create(Guid surveyResponseId, Guid surveyQuestionId, string? answerText, int? answerRating)
    {
        if (surveyResponseId == Guid.Empty)
            throw new ArgumentException("Survey response is required.", nameof(surveyResponseId));

        if (surveyQuestionId == Guid.Empty)
            throw new ArgumentException("Survey question is required.", nameof(surveyQuestionId));

        if (string.IsNullOrWhiteSpace(answerText) && answerRating is null)
            throw new ArgumentException("Either answer text or an answer rating is required.", nameof(answerText));

        if (answerRating is not null and (< 1 or > 5))
            throw new ArgumentException("Answer rating must be between 1 and 5.", nameof(answerRating));

        return new SurveyAnswer
        {
            SurveyResponseId = surveyResponseId,
            SurveyQuestionId = surveyQuestionId,
            AnswerText = string.IsNullOrWhiteSpace(answerText) ? null : answerText.Trim(),
            AnswerRating = answerRating
        };
    }
}
