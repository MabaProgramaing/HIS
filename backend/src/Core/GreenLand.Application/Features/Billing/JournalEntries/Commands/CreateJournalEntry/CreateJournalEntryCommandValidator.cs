using FluentValidation;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

public sealed class CreateJournalEntryCommandValidator : AbstractValidator<CreateJournalEntryCommand>
{
    public CreateJournalEntryCommandValidator()
    {
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).NotEmpty();
            line.RuleFor(l => l.CurrencyCode).NotEmpty().Length(3);
            line.RuleFor(l => l.DebitAmount).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.CreditAmount).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l)
                .Must(l => l.DebitAmount > 0 != l.CreditAmount > 0)
                .WithMessage("Exactly one of debit or credit amount must be greater than zero.");
        });
    }
}
