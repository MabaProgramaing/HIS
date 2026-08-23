using FluentValidation;

namespace GreenLand.Application.Features.Hr.Positions.Commands.CreatePosition;

public sealed class CreatePositionCommandValidator : AbstractValidator<CreatePositionCommand>
{
    public CreatePositionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.EmploymentType).IsInEnum();
        RuleFor(x => x.Fte).GreaterThan(0).LessThanOrEqualTo(1);
        RuleFor(x => x.BudgetedSalary).GreaterThanOrEqualTo(0).When(x => x.BudgetedSalary is not null);
    }
}
