using FluentValidation;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxGroupTransaction;

public sealed class RecordTaxGroupTransactionCommandValidator : AbstractValidator<RecordTaxGroupTransactionCommand>
{
    public RecordTaxGroupTransactionCommandValidator()
    {
        RuleFor(x => x.TaxGroupId).NotEmpty();
        RuleFor(x => x.TaxableAmount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.OffsetAccountId).NotEmpty();
        RuleFor(x => x.MemberAccounts).NotEmpty().WithMessage("At least one member account is required.");
    }
}
