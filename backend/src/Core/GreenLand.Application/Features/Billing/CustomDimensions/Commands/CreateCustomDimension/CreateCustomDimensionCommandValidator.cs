using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Commands.CreateCustomDimension;

public sealed class CreateCustomDimensionCommandValidator : AbstractValidator<CreateCustomDimensionCommand>
{
    public CreateCustomDimensionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
