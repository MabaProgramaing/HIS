using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesChannels.Commands.CreateSalesChannel;

public sealed class CreateSalesChannelCommandValidator : AbstractValidator<CreateSalesChannelCommand>
{
    public CreateSalesChannelCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
