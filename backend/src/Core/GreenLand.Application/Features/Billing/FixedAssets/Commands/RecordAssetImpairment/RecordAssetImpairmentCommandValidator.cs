using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;

public sealed class RecordAssetImpairmentCommandValidator : AbstractValidator<RecordAssetImpairmentCommand>
{
    public RecordAssetImpairmentCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.ImpairmentAmount).GreaterThan(0);
        RuleFor(x => x.ImpairmentLossAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
