using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;

public sealed class MergeFixedAssetsCommandValidator : AbstractValidator<MergeFixedAssetsCommand>
{
    public MergeFixedAssetsCommandValidator()
    {
        RuleFor(x => x.SourceFixedAssetIds).Must(ids => ids.Count >= 2).WithMessage("At least two assets must be merged together.");
        RuleFor(x => x.SourceFixedAssetIds).Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("The same asset cannot be merged into itself twice.");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.ResidualValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.UsefulLifeMonths).GreaterThan(0);
        RuleFor(x => x.DepreciationStartDate).GreaterThanOrEqualTo(x => x.AcquisitionDate);
    }
}
