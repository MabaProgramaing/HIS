using FluentValidation;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudgetVersion;

public sealed class CreateBudgetVersionCommandValidator : AbstractValidator<CreateBudgetVersionCommand>
{
    public CreateBudgetVersionCommandValidator()
    {
        RuleFor(x => x.SourceBudgetId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Version).Must(v => v is BudgetVersion.Revised or BudgetVersion.Forecast).WithMessage("A new version is a Revised or a Forecast budget.");
    }
}
