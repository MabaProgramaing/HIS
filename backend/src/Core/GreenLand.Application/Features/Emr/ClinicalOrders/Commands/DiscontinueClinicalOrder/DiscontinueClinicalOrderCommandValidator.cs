using FluentValidation;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.DiscontinueClinicalOrder;

public sealed class DiscontinueClinicalOrderCommandValidator : AbstractValidator<DiscontinueClinicalOrderCommand>
{
    public DiscontinueClinicalOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
