using FluentValidation;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.SetMyNotificationPreferences;

public sealed class SetMyNotificationPreferencesCommandValidator : AbstractValidator<SetMyNotificationPreferencesCommand>
{
    public SetMyNotificationPreferencesCommandValidator()
    {
        RuleFor(x => x.Preferences).NotNull();
        RuleFor(x => x.Preferences.Count).LessThanOrEqualTo(200).When(x => x.Preferences is not null);
        RuleForEach(x => x.Preferences).ChildRules(p =>
        {
            p.RuleFor(i => i.AlertType).NotEmpty().MaximumLength(64);
            p.RuleFor(i => i.Channel).IsInEnum();
        });
        RuleFor(x => x.Language).Must(l => BillingNotificationProfile.IsSupported(l)).When(x => x.Language is not null)
            .WithMessage("Language must be 'en' or 'ar'.");
    }
}
