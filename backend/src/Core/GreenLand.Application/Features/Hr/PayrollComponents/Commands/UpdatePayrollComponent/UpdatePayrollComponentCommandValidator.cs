using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.UpdatePayrollComponent;

public sealed class UpdatePayrollComponentCommandValidator : AbstractValidator<UpdatePayrollComponentCommand>
{
    public UpdatePayrollComponentCommandValidator()
    {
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
