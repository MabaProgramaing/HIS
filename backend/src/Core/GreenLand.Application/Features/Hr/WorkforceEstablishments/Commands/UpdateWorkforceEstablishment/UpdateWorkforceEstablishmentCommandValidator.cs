using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.UpdateWorkforceEstablishment;

public sealed class UpdateWorkforceEstablishmentCommandValidator : AbstractValidator<UpdateWorkforceEstablishmentCommand>
{
    public UpdateWorkforceEstablishmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ApprovedHeadcount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.BudgetedSalaryTotal).GreaterThanOrEqualTo(0).When(x => x.BudgetedSalaryTotal is not null);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo is not null)
            .WithMessage("Effective-to date cannot be before effective-from date.");
    }
}
