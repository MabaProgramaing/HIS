using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;

public sealed class CreateFixedAssetCommandValidator : AbstractValidator<CreateFixedAssetCommand>
{
    public CreateFixedAssetCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.AssetAccountId).NotEmpty();
        RuleFor(x => x.AccumulatedDepreciationAccountId).NotEmpty();
        RuleFor(x => x.DepreciationExpenseAccountId).NotEmpty();
        RuleFor(x => x.AcquisitionCost).GreaterThan(0m);
        RuleFor(x => x.ResidualValue).GreaterThanOrEqualTo(0m).LessThan(x => x.AcquisitionCost);
        RuleFor(x => x.UsefulLifeMonths).GreaterThan(0);
        RuleFor(x => x.DepreciationStartDate).GreaterThanOrEqualTo(x => x.AcquisitionDate);
    }
}
