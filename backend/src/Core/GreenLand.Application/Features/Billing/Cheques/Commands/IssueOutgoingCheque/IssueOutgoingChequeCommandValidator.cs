using FluentValidation;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;

public sealed class IssueOutgoingChequeCommandValidator : AbstractValidator<IssueOutgoingChequeCommand>
{
    public IssueOutgoingChequeCommandValidator()
    {
        RuleFor(x => x.ChequeNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.BankAccountId).NotEmpty();
        RuleFor(x => x.PayeeName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.OffsetAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.DueDate is not null);
    }
}
