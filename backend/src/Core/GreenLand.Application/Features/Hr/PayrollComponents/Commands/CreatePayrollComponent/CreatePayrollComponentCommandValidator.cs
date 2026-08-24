using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.CreatePayrollComponent;

public sealed class CreatePayrollComponentCommandValidator : AbstractValidator<CreatePayrollComponentCommand>
{
    public CreatePayrollComponentCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty();
        RuleFor(x => x.Name).NotEmpty();

        RuleFor(x => x.SourceEventType)
            .NotNull()
            .When(x => x.CalculationMethod == PayrollCalculationMethod.SourceEventAmount)
            .WithMessage("A source event type is required when the calculation method is SourceEventAmount.");

        RuleFor(x => x.RateValue)
            .NotNull()
            .When(x => x.CalculationMethod != PayrollCalculationMethod.SourceEventAmount && !x.RequiresManualAmountPerRun)
            .WithMessage("A rate value is required unless the amount is entered manually per run.");
    }
}
