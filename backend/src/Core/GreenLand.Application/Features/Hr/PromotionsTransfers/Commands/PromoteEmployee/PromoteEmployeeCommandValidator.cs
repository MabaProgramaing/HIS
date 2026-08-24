using FluentValidation;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Commands.PromoteEmployee;

public sealed class PromoteEmployeeCommandValidator : AbstractValidator<PromoteEmployeeCommand>
{
    public PromoteEmployeeCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.NewPositionId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.ProposedSalary).GreaterThan(0).When(x => x.ProposedSalary is not null);
        RuleFor(x => x.Justification).MaximumLength(2000);
        RuleFor(x => x.DepartmentBudgetAmount).GreaterThanOrEqualTo(0).When(x => x.DepartmentBudgetAmount is not null);
    }
}
