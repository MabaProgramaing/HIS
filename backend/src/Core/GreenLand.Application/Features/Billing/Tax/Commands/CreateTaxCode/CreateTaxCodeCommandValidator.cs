using FluentValidation;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;

public sealed class CreateTaxCodeCommandValidator : AbstractValidator<CreateTaxCodeCommand>
{
    public CreateTaxCodeCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Rate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
