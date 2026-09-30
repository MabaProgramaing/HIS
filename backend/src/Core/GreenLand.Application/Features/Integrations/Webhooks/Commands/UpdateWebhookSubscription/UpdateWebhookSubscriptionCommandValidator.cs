using FluentValidation;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.UpdateWebhookSubscription;

public sealed class UpdateWebhookSubscriptionCommandValidator : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Url).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.EventTypes).NotEmpty();
    }
}
