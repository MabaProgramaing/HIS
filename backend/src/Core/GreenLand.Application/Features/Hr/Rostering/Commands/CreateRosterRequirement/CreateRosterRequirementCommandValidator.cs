using FluentValidation;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterRequirement;

public sealed class CreateRosterRequirementCommandValidator : AbstractValidator<CreateRosterRequirementCommand>
{
    public CreateRosterRequirementCommandValidator()
    {
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.ShiftId).NotEmpty();
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.MinimumCount).GreaterThan(0);
    }
}
