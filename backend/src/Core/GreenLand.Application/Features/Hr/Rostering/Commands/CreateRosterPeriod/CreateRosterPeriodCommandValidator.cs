using FluentValidation;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterPeriod;

public sealed class CreateRosterPeriodCommandValidator : AbstractValidator<CreateRosterPeriodCommand>
{
    public CreateRosterPeriodCommandValidator()
    {
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart);
    }
}
