using FluentValidation;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.CreateFacilityBankAccount;

public sealed class CreateFacilityBankAccountCommandValidator : AbstractValidator<CreateFacilityBankAccountCommand>
{
    public CreateFacilityBankAccountCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Iban).MaximumLength(64);
    }
}
