using FluentValidation;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.SeedCycleCountFromRfidReads;

public sealed class SeedCycleCountFromRfidReadsCommandValidator : AbstractValidator<SeedCycleCountFromRfidReadsCommand>
{
    /// <summary>
    /// A portal read older than this is not evidence of what is on the shelf now. Long enough for an
    /// overnight session; short enough that last week's trolley traffic cannot seed today's count.
    /// </summary>
    public static readonly TimeSpan MaxWindow = TimeSpan.FromDays(7);

    public SeedCycleCountFromRfidReadsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.LocationId).NotEqual(Guid.Empty).When(x => x.LocationId.HasValue);

        RuleFor(x => x.To)
            .GreaterThan(x => x.From)
            .WithMessage("The read window must end after it starts.");

        RuleFor(x => x)
            .Must(x => x.To - x.From <= MaxWindow)
            .WithMessage($"The read window cannot be longer than {MaxWindow.TotalDays:0} days.")
            .When(x => x.To > x.From);
    }
}
