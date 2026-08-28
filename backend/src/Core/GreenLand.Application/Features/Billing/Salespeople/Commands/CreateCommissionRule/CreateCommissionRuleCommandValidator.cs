using FluentValidation;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateCommissionRule;

public sealed class CreateCommissionRuleCommandValidator : AbstractValidator<CreateCommissionRuleCommand>
{
    public CreateCommissionRuleCommandValidator()
    {
        RuleFor(x => x.SalespersonId).NotEmpty();
        RuleFor(x => x.MinimumRevenue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CommissionPercentage).InclusiveBetween(0, 100);
    }
}
