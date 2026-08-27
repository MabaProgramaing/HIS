using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One question on a <see cref="Survey"/> (spec §199).</summary>
public sealed class SurveyQuestion : AuditableEntity
{
    public Guid SurveyId { get; private set; }

    public string Text { get; private set; } = null!;

    public SurveyQuestionType QuestionType { get; private set; }

    public int DisplayOrder { get; private set; }

    private SurveyQuestion()
    {
    }

    public static SurveyQuestion Create(Guid surveyId, string text, SurveyQuestionType questionType, int displayOrder)
    {
        if (surveyId == Guid.Empty)
            throw new ArgumentException("Survey is required.", nameof(surveyId));

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Question text is required.", nameof(text));

        return new SurveyQuestion
        {
            SurveyId = surveyId,
            Text = text.Trim(),
            QuestionType = questionType,
            DisplayOrder = displayOrder
        };
    }
}
