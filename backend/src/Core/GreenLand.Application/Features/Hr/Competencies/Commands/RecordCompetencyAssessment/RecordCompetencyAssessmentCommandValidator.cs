using FluentValidation;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.RecordCompetencyAssessment;

public sealed class RecordCompetencyAssessmentCommandValidator : AbstractValidator<RecordCompetencyAssessmentCommand>
{
    public RecordCompetencyAssessmentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.CompetencyId).NotEmpty();
        RuleFor(x => x.AssessorId).NotEmpty();
        RuleFor(x => x.Result).IsInEnum();
        RuleFor(x => x.Score).InclusiveBetween(0, 100).When(x => x.Score is not null);
        RuleFor(x => x.Evidence).MaximumLength(2000);
    }
}
