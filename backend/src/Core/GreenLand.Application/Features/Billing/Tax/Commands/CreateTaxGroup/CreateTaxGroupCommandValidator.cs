using FluentValidation;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxGroup;

public sealed class CreateTaxGroupCommandValidator : AbstractValidator<CreateTaxGroupCommand>
{
    public CreateTaxGroupCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
