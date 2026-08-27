using FluentValidation;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.CreateSurvey;

public sealed class CreateSurveyCommandValidator : AbstractValidator<CreateSurveyCommand>
{
    public CreateSurveyCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SurveyType).IsInEnum();
        RuleFor(x => x.ClosesAt).GreaterThanOrEqualTo(x => x.OpensAt).When(x => x.ClosesAt is not null && x.OpensAt is not null);
        RuleFor(x => x.Questions).NotEmpty();

        RuleForEach(x => x.Questions).ChildRules(question =>
        {
            question.RuleFor(q => q.Text).NotEmpty().MaximumLength(1000);
            question.RuleFor(q => q.QuestionType).IsInEnum();
        });
    }
}
