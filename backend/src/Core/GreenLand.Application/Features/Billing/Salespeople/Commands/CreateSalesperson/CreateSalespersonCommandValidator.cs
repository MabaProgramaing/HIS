using FluentValidation;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesperson;

public sealed class CreateSalespersonCommandValidator : AbstractValidator<CreateSalespersonCommand>
{
    public CreateSalespersonCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.CommissionPercentage).InclusiveBetween(0m, 100m);
    }
}
