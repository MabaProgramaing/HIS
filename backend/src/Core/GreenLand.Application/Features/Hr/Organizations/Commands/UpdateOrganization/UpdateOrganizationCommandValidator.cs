using FluentValidation;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.UpdateOrganization;

public sealed class UpdateOrganizationCommandValidator : AbstractValidator<UpdateOrganizationCommand>
{
    public UpdateOrganizationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.LegalName).MaximumLength(300);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}
