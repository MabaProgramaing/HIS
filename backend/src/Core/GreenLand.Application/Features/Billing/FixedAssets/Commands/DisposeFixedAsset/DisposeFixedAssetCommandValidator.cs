using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;

public sealed class DisposeFixedAssetCommandValidator : AbstractValidator<DisposeFixedAssetCommand>
{
    public DisposeFixedAssetCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.LossOnDisposalAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
