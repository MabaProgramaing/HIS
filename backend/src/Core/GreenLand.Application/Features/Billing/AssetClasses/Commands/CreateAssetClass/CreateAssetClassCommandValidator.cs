using FluentValidation;

namespace GreenLand.Application.Features.Billing.AssetClasses.Commands.CreateAssetClass;

public sealed class CreateAssetClassCommandValidator : AbstractValidator<CreateAssetClassCommand>
{
    public CreateAssetClassCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AssetCategoryId).NotEmpty();
    }
}
