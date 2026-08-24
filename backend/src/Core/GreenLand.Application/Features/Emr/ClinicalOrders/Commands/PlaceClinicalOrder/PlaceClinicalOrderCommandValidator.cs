using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;

public sealed class PlaceClinicalOrderCommandValidator : AbstractValidator<PlaceClinicalOrderCommand>
{
    public PlaceClinicalOrderCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.OrderType).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.ClinicalIndication).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Instructions).MaximumLength(2000);
    }
}
