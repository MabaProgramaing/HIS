using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.Import;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;

public sealed class ImportBankStatementLinesCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IEnumerable<IBankStatementParser> parsers)
    : IRequestHandler<ImportBankStatementLinesCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ImportBankStatementLinesCommand request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.BankReconciliations
            .Include(r => r.StatementLines)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure<int>(Error.NotFound("BankStatementImport.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        var parser = parsers.FirstOrDefault(p => string.Equals(p.Format, request.Format, StringComparison.OrdinalIgnoreCase));

        if (parser is null)
            return Result.Failure<int>(Error.Validation("BankStatementImport.UnknownFormat", $"'{request.Format}' is not a supported import format."));

        IReadOnlyList<ParsedBankStatementLine> parsedLines;

        try
        {
            parsedLines = parser.Parse(request.Content);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return Result.Failure<int>(Error.Validation("BankStatementImport.InvalidFormat", ex.Message));
        }

        var newLines = new List<BankStatementLine>();

        try
        {
            foreach (var parsed in parsedLines)
                newLines.Add(reconciliation.AddStatementLine(parsed.TransactionDate, parsed.Description, parsed.Amount, parsed.ReferenceNumber));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<int>(Error.Validation("BankStatementImport.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<int>(Error.Validation("BankStatementImport.InvalidLine", ex.Message));
        }

        unitOfWork.Repository<BankReconciliation>().Update(reconciliation);

        // EF infers newly-added children of an already-tracked, pre-existing parent as Modified
        // rather than Added -- see AddBankStatementLineCommandHandler's identical line.
        dbContext.BankStatementLines.AddRange(newLines);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(newLines.Count);
    }
}
