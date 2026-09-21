using FluentValidation;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;

public sealed class IssueApiKeyCommandValidator : AbstractValidator<IssueApiKeyCommand>
{
    public IssueApiKeyCommandValidator()
    {
        RuleFor(x => x.ClientApplicationId).NotEmpty();
        RuleFor(x => x.Label).MaximumLength(100);
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 3650).When(x => x.ExpiresInDays is not null);
    }
}
