using FluentValidation;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;

public sealed class RecordTaxTransactionCommandValidator : AbstractValidator<RecordTaxTransactionCommand>
{
    public RecordTaxTransactionCommandValidator()
    {
        RuleFor(x => x.TaxCodeId).NotEmpty();
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.TaxableAmount).GreaterThan(0);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.TaxAccountId).NotEmpty();
        RuleFor(x => x.OffsetAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
