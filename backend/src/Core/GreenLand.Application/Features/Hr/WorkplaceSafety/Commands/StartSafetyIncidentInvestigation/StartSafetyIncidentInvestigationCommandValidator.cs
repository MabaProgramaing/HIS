using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.StartSafetyIncidentInvestigation;

public sealed class StartSafetyIncidentInvestigationCommandValidator : AbstractValidator<StartSafetyIncidentInvestigationCommand>
{
    public StartSafetyIncidentInvestigationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InvestigatorId).NotEmpty();
    }
}
