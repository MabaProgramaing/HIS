using FluentValidation;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;

public sealed class RunDepreciationCommandValidator : AbstractValidator<RunDepreciationCommand>
{
    public RunDepreciationCommandValidator()
    {
        RuleFor(x => x.FixedAssetId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
