using FluentValidation;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.DiscontinueMedicationOrder;

public sealed class DiscontinueMedicationOrderCommandValidator : AbstractValidator<DiscontinueMedicationOrderCommand>
{
    public DiscontinueMedicationOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
