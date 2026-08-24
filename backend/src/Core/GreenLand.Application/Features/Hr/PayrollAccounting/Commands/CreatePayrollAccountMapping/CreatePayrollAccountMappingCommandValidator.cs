using FluentValidation;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;

public sealed class CreatePayrollAccountMappingCommandValidator : AbstractValidator<CreatePayrollAccountMappingCommand>
{
    public CreatePayrollAccountMappingCommandValidator()
    {
        RuleFor(x => x.AccountCode).NotEmpty();
        RuleFor(x => x.AccountName).NotEmpty();
        RuleFor(x => x)
            .Must(x => x.ComponentType is not null || x.PayrollComponentId is not null)
            .WithMessage("Either a component type or a specific payroll component is required.");
    }
}
