using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.StartDisciplinaryInvestigation;

public sealed class StartDisciplinaryInvestigationCommandValidator : AbstractValidator<StartDisciplinaryInvestigationCommand>
{
    public StartDisciplinaryInvestigationCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.InvestigatorId).NotEmpty();
    }
}
