using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;

public sealed class CreateBankAccountCommandValidator : AbstractValidator<CreateBankAccountCommand>
{
    public CreateBankAccountCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.GlAccountId).NotEmpty();
        RuleFor(x => x.Iban).MaximumLength(64);
        RuleFor(x => x.Swift).MaximumLength(16);
    }
}
