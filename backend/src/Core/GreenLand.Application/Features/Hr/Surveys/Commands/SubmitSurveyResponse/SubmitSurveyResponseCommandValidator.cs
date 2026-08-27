using FluentValidation;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;

public sealed class SubmitSurveyResponseCommandValidator : AbstractValidator<SubmitSurveyResponseCommand>
{
    public SubmitSurveyResponseCommandValidator()
    {
        RuleFor(x => x.SurveyId).NotEmpty();
        RuleFor(x => x.Answers).NotEmpty();

        RuleForEach(x => x.Answers).ChildRules(answer =>
        {
            answer.RuleFor(a => a.SurveyQuestionId).NotEmpty();
            answer.RuleFor(a => a.AnswerRating).InclusiveBetween(1, 5).When(a => a.AnswerRating is not null);
        });
    }
}
