using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;

public sealed class RevalueFixedAssetCommandValidator : AbstractValidator<RevalueFixedAssetCommand>
{
    public RevalueFixedAssetCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.AdjustmentAmount).NotEqual(0m);
        RuleFor(x => x.RevaluationAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
