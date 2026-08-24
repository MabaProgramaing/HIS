using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.CreateWorkforceEstablishment;

public sealed class CreateWorkforceEstablishmentCommandValidator : AbstractValidator<CreateWorkforceEstablishmentCommand>
{
    public CreateWorkforceEstablishmentCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.ApprovedHeadcount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.BudgetedSalaryTotal).GreaterThanOrEqualTo(0).When(x => x.BudgetedSalaryTotal is not null);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo is not null)
            .WithMessage("Effective-to date cannot be before effective-from date.");
    }
}
