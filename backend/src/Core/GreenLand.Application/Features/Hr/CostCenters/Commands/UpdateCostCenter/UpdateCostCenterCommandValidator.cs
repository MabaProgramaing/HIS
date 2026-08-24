using FluentValidation;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.UpdateCostCenter;

public sealed class UpdateCostCenterCommandValidator : AbstractValidator<UpdateCostCenterCommand>
{
    public UpdateCostCenterCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ArabicName).MaximumLength(300);
    }
}
