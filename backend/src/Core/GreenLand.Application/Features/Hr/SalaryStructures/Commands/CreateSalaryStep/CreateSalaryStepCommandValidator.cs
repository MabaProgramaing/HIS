using FluentValidation;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryStep;

public sealed class CreateSalaryStepCommandValidator : AbstractValidator<CreateSalaryStepCommand>
{
    public CreateSalaryStepCommandValidator()
    {
        RuleFor(x => x.SalaryBandId).NotEmpty();
        RuleFor(x => x.StepNumber).GreaterThan(0);
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
    }
}
