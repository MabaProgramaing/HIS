using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;

public sealed class MatchBankStatementLineCommandValidator : AbstractValidator<MatchBankStatementLineCommand>
{
    public MatchBankStatementLineCommandValidator()
    {
        RuleFor(x => x.BankReconciliationId).NotEmpty();
        RuleFor(x => x.StatementLineId).NotEmpty();
        RuleFor(x => x.BankTransactionId).NotEmpty();
    }
}
