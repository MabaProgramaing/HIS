using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RecordDisciplinaryDecision;

public sealed class RecordDisciplinaryDecisionCommandValidator : AbstractValidator<RecordDisciplinaryDecisionCommand>
{
    public RecordDisciplinaryDecisionCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.DecisionSummary).NotEmpty().MaximumLength(2000);
    }
}
