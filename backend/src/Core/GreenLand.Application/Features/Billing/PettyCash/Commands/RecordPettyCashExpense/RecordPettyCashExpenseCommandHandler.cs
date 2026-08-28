using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;

public sealed class RecordPettyCashExpenseCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordPettyCashExpenseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPettyCashExpenseCommand request, CancellationToken cancellationToken)
    {
        var fund = await dbContext.PettyCashFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == request.FundId, cancellationToken);

        if (fund is null)
            return Result.Failure<Guid>(Error.Validation("PettyCashExpense.InvalidFund", "The specified petty cash fund does not exist."));

        if (!fund.IsActive)
            return Result.Failure<Guid>(Error.Validation("PettyCashExpense.InactiveFund", "The specified petty cash fund is deactivated."));

        var expenseAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ExpenseAccountId, cancellationToken);

        if (expenseAccount is null || !expenseAccount.IsPostingAccount || !expenseAccount.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "PettyCashExpense.InvalidExpenseAccount", $"Expense account must be an active posting account (was {(expenseAccount is null ? "not found" : expenseAccount.Code)})."));

        PettyCashTransaction transaction;

        try
        {
            transaction = PettyCashTransaction.CreateExpense(
                id => $"PCX-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                request.FundId, request.Amount, request.TransactionDate, request.ExpenseAccountId, request.Description);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PettyCashExpense.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PettyCashTransaction>().AddAsync(transaction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
