using FluentValidation;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Commands.CreateNumberingSequence;

public sealed class CreateNumberingSequenceCommandValidator : AbstractValidator<CreateNumberingSequenceCommand>
{
    public CreateNumberingSequenceCommandValidator()
    {
        RuleFor(x => x.SequenceType).IsInEnum();
        RuleFor(x => x.Prefix).NotNull().MaximumLength(20);
        RuleFor(x => x.Padding).InclusiveBetween(0, 10);
        RuleFor(x => x.StartingValue).GreaterThanOrEqualTo(1);
    }
}
