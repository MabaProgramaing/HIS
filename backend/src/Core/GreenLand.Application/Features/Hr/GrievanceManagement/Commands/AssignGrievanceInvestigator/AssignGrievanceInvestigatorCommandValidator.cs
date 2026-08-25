using FluentValidation;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AssignGrievanceInvestigator;

public sealed class AssignGrievanceInvestigatorCommandValidator : AbstractValidator<AssignGrievanceInvestigatorCommand>
{
    public AssignGrievanceInvestigatorCommandValidator()
    {
        RuleFor(x => x.GrievanceId).NotEmpty();
        RuleFor(x => x.InvestigatorId).NotEmpty();
    }
}
