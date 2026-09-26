using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;

public sealed class SplitFixedAssetCommandValidator : AbstractValidator<SplitFixedAssetCommand>
{
    public SplitFixedAssetCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.Parts).Must(parts => parts.Count >= 2).WithMessage("An asset must be split into at least two parts.");

        RuleForEach(x => x.Parts).ChildRules(part =>
        {
            part.RuleFor(p => p.Code).NotEmpty().MaximumLength(32);
            part.RuleFor(p => p.Name).NotEmpty().MaximumLength(200);
            part.RuleFor(p => p.SerialNumber).MaximumLength(100);
            part.RuleFor(p => p.AcquisitionCost).GreaterThan(0m);
            part.RuleFor(p => p.ResidualValue).GreaterThanOrEqualTo(0m).LessThan(p => p.AcquisitionCost);
            part.RuleFor(p => p.UsefulLifeMonths).GreaterThan(0);
        });
    }
}
