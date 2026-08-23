using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.CancelClinicalOrder;

public sealed class CancelClinicalOrderCommandValidator : AbstractValidator<CancelClinicalOrderCommand>
{
    public CancelClinicalOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
