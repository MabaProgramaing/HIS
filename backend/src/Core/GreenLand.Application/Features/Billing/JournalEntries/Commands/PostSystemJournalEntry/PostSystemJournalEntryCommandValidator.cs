using FluentValidation;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.PostSystemJournalEntry;

/// <summary>
/// The same line rules as the hand-keyed <c>CreateJournalEntryCommandValidator</c>, plus the source reference
/// this command always carries: it is the idempotency key (HIS-223), so a blank one would make every
/// re-drive of the same event look new.
/// </summary>
public sealed class PostSystemJournalEntryCommandValidator : AbstractValidator<PostSystemJournalEntryCommand>
{
    public PostSystemJournalEntryCommandValidator()
    {
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.SourceType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SourceId).NotEmpty();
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
