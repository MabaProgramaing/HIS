using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;

public sealed class SellFixedAssetCommandValidator : AbstractValidator<SellFixedAssetCommand>
{
    public SellFixedAssetCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.SaleProceeds).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ProceedsAccountId).NotEmpty();
        RuleFor(x => x.GainOrLossAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
