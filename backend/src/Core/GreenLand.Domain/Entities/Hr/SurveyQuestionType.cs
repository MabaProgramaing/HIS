namespace GreenLand.Domain.Entities.Hr;

/// <summary>Kept deliberately small (spec §199 needs simple forms, not a generic question-type
/// framework) -- a <see cref="SurveyQuestion"/> is one of these three shapes.</summary>
public enum SurveyQuestionType
{
    Rating1To5 = 1,
    FreeText = 2,
    YesNo = 3
}
