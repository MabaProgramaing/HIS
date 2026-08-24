using FluentValidation;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.CreateOrganization;

public sealed class CreateOrganizationCommandValidator : AbstractValidator<CreateOrganizationCommand>
{
    public CreateOrganizationCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.LegalName).MaximumLength(300);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}
