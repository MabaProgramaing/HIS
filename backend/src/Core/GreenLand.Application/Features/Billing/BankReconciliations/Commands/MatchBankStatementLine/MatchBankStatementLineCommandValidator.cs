using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;

public sealed class MatchBankStatementLineCommandValidator : AbstractValidator<MatchBankStatementLineCommand>
{
    public MatchBankStatementLineCommandValidator()
    {
        RuleFor(x => x.BankReconciliationId).NotEmpty();
        RuleFor(x => x.StatementLineId).NotEmpty();
        RuleFor(x => x.BankTransactionIds).Must(ids => ids.Count > 0).WithMessage("At least one bank transaction is required.");
        RuleFor(x => x.BankTransactionIds).Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("The same bank transaction cannot be matched twice in one request.");
        RuleForEach(x => x.BankTransactionIds).NotEmpty();
    }
}
