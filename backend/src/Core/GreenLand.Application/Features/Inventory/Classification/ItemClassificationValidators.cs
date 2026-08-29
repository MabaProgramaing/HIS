using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Classification;

/// <summary>
/// Shape checks for the classification commands.
///
/// The threshold ordering (0 &lt; A &lt; B &lt; 100) is checked in the handler as well, because it is
/// a relationship between three values rather than a property of any one of them and the handler
/// returns a single clear message for it. What is added here is the per-value bound, so an obviously
/// impossible threshold is rejected before the analysis reads the ledger.
/// </summary>
public sealed class RunAbcAnalysisCommandValidator : AbstractValidator<RunAbcAnalysisCommand>
{
    public RunAbcAnalysisCommandValidator()
    {
        RuleFor(x => x.ClassAThresholdPercent).InclusiveBetween(0.01m, 99.99m);
        RuleFor(x => x.ClassBThresholdPercent).InclusiveBetween(0.01m, 99.99m);

        RuleFor(x => x.PeriodEnd)
            .GreaterThanOrEqualTo(x => x.PeriodStart)
            .WithMessage("The period ends before it starts.");
    }
}

public sealed class SetItemVedCommandValidator : AbstractValidator<SetItemVedCommand>
{
    public SetItemVedCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Ved).IsInEnum();
        RuleFor(x => x.Rationale).MaximumLength(1024);
    }
}
