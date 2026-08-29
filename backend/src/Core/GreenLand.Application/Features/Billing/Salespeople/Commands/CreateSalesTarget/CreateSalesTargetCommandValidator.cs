using FluentValidation;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesTarget;

public sealed class CreateSalesTargetCommandValidator : AbstractValidator<CreateSalesTargetCommand>
{
    public CreateSalesTargetCommandValidator()
    {
        RuleFor(x => x.SalespersonId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.TargetAmount).GreaterThan(0);
    }
}
