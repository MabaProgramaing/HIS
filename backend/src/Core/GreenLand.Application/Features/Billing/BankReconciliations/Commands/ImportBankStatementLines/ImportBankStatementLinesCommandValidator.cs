using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;

public sealed class ImportBankStatementLinesCommandValidator : AbstractValidator<ImportBankStatementLinesCommand>
{
    public ImportBankStatementLinesCommandValidator()
    {
        RuleFor(x => x.BankReconciliationId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.Format).NotEmpty();
    }
}
