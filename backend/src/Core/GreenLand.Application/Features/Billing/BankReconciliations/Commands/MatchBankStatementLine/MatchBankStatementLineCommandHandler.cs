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
            .Include(r => r.StatementLines)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure(Error.NotFound("BankStatementLine.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        var line = reconciliation.StatementLines.FirstOrDefault(l => l.Id == request.StatementLineId);

        if (line is null)
            return Result.Failure(Error.NotFound("BankStatementLine.LineNotFound", $"Statement line '{request.StatementLineId}' was not found on this reconciliation."));

        var transaction = await dbContext.BankTransactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.BankTransactionId, cancellationToken);

        if (transaction is null)
            return Result.Failure(Error.Validation("BankStatementLine.InvalidTransaction", "The specified bank transaction does not exist."));

        if (transaction.BankAccountId != reconciliation.BankAccountId)
            return Result.Failure(Error.Validation("BankStatementLine.WrongBankAccount", "That transaction belongs to a different bank account."));

        var alreadyMatched = await dbContext.BankStatementLines.AsNoTracking()
            .AnyAsync(l => l.MatchedBankTransactionId == request.BankTransactionId, cancellationToken);

        if (alreadyMatched)
            return Result.Failure(Error.Conflict("BankStatementLine.TransactionAlreadyMatched", "That transaction is already matched to a statement line."));

        var signedAmount = transaction.Type is BankTransactionType.Deposit or BankTransactionType.TransferIn ? transaction.Amount : -transaction.Amount;

        if (signedAmount != line.Amount)
            return Result.Failure(Error.Validation(
                "BankStatementLine.AmountMismatch", $"Transaction's signed amount ({signedAmount}) does not match the statement line's amount ({line.Amount})."));

        try
        {
            reconciliation.MatchLine(request.StatementLineId, request.BankTransactionId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("BankStatementLine.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<BankReconciliation>().Update(reconciliation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
