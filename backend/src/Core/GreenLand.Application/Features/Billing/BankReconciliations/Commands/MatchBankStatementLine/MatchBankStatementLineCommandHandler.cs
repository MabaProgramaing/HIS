using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;

public sealed class MatchBankStatementLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<MatchBankStatementLineCommand, Result>
{
    public async Task<Result> Handle(MatchBankStatementLineCommand request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.BankReconciliations
            .Include(r => r.StatementLines).ThenInclude(l => l.Matches)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure(Error.NotFound("BankStatementLine.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        var line = reconciliation.StatementLines.FirstOrDefault(l => l.Id == request.StatementLineId);

        if (line is null)
            return Result.Failure(Error.NotFound("BankStatementLine.LineNotFound", $"Statement line '{request.StatementLineId}' was not found on this reconciliation."));

        var transactionIds = request.BankTransactionIds;
        var transactions = await dbContext.BankTransactions.AsNoTracking().Where(t => transactionIds.Contains(t.Id)).ToListAsync(cancellationToken);

        if (transactions.Count != transactionIds.Count)
            return Result.Failure(Error.Validation("BankStatementLine.InvalidTransaction", "One or more of the specified bank transactions do not exist."));

        if (transactions.Any(t => t.BankAccountId != reconciliation.BankAccountId))
            return Result.Failure(Error.Validation("BankStatementLine.WrongBankAccount", "One or more of the transactions belong to a different bank account."));

        var alreadyMatched = await dbContext.BankStatementLineMatches.AsNoTracking()
            .AnyAsync(m => transactionIds.Contains(m.BankTransactionId), cancellationToken);

        if (alreadyMatched)
            return Result.Failure(Error.Conflict("BankStatementLine.TransactionAlreadyMatched", "One or more of the transactions is already matched to a statement line."));

        var totalSignedAmount = transactions.Sum(t => t.Type is BankTransactionType.Deposit or BankTransactionType.TransferIn ? t.Amount : -t.Amount);

        if (totalSignedAmount != line.Amount)
            return Result.Failure(Error.Validation(
                "BankStatementLine.AmountMismatch", $"Transactions' combined signed amount ({totalSignedAmount}) does not match the statement line's amount ({line.Amount})."));

        try
        {
            reconciliation.MatchLine(request.StatementLineId, transactionIds);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("BankStatementLine.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<BankReconciliation>().Update(reconciliation);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified
        // rather than Added -- see AddBankStatementLineCommandHandler's identical line.
        dbContext.BankStatementLineMatches.AddRange(line.Matches);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
