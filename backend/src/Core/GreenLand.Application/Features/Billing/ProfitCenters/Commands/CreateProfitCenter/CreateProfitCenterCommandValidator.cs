using FluentValidation;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Commands.CreateProfitCenter;

public sealed class CreateProfitCenterCommandValidator : AbstractValidator<CreateProfitCenterCommand>
{
    public CreateProfitCenterCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
