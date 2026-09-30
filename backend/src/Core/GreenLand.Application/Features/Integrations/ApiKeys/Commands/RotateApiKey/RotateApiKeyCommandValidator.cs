using FluentValidation;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;

public sealed class RotateApiKeyCommandValidator : AbstractValidator<RotateApiKeyCommand>
{
    public RotateApiKeyCommandValidator()
    {
        RuleFor(x => x.ClientApplicationId).NotEmpty();
        RuleFor(x => x.KeyId).NotEmpty();
        RuleFor(x => x.GraceHours).InclusiveBetween(0, 168);
    }
}
