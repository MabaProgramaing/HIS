using FluentValidation;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.AdvanceSalaryStep;

public sealed class AdvanceSalaryStepCommandValidator : AbstractValidator<AdvanceSalaryStepCommand>
{
    public AdvanceSalaryStepCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.NewContractNumber).NotEmpty().MaximumLength(64);
    }
}
