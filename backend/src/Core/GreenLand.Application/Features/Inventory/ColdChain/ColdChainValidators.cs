using FluentValidation;

namespace GreenLand.Application.Features.Inventory.ColdChain;

/// <summary>
/// Shape checks for the cold-chain commands.
///
/// The plausible-range check on a reading (-100 to 100 °C) is stated here as well as in
/// <c>TemperatureReading.Create</c>, and that repetition is deliberate: a mistyped reading is the
/// most likely bad input on this endpoint, and catching it before the handler opens a transaction is
/// worth one duplicated bound.
/// </summary>
public sealed class RecordTemperatureReadingCommandValidator : AbstractValidator<RecordTemperatureReadingCommand>
{
    public RecordTemperatureReadingCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Source).IsInEnum();

        RuleFor(x => x.TemperatureCelsius)
            .InclusiveBetween(-100m, 100m)
            .WithMessage("That reading is outside any plausible range for hospital storage; check the units.");

        RuleFor(x => x.HumidityPercent).InclusiveBetween(0m, 100m).When(x => x.HumidityPercent.HasValue);

        RuleFor(x => x.DeviceReference).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(512);
    }
}

public sealed class ReviewTemperatureExcursionCommandValidator : AbstractValidator<ReviewTemperatureExcursionCommand>
{
    public ReviewTemperatureExcursionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        // Required as well as bounded: an assessment with no reasoning is what an inspector asks for
        // and cannot be given.
        RuleFor(x => x.ReviewNotes).NotEmpty().MaximumLength(2048);
    }
}
