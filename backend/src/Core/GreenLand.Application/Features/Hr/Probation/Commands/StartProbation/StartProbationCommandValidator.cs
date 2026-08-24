using FluentValidation;

namespace GreenLand.Application.Features.Hr.Probation.Commands.StartProbation;

public sealed class StartProbationCommandValidator : AbstractValidator<StartProbationCommand>
{
    public StartProbationCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.PeriodMonths).GreaterThan(0).LessThanOrEqualTo(24);
    }
}
