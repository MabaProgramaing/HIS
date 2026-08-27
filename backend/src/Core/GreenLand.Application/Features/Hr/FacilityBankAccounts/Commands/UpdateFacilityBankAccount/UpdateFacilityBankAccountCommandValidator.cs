using FluentValidation;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.UpdateFacilityBankAccount;

public sealed class UpdateFacilityBankAccountCommandValidator : AbstractValidator<UpdateFacilityBankAccountCommand>
{
    public UpdateFacilityBankAccountCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Iban).MaximumLength(64);
    }
}
