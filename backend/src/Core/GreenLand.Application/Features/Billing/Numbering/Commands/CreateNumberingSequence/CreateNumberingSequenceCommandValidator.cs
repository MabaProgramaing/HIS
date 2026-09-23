using FluentValidation;

namespace GreenLand.Application.Features.Billing.Numbering.Commands.CreateNumberingSequence;

public sealed class CreateNumberingSequenceCommandValidator : AbstractValidator<CreateNumberingSequenceCommand>
{
    public CreateNumberingSequenceCommandValidator()
    {
        RuleFor(x => x.FiscalYearId).NotEmpty();
        RuleFor(x => x.Prefix).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Padding).InclusiveBetween(1, 10);
        RuleFor(x => x.StartingValue).GreaterThanOrEqualTo(1);
    }
}
