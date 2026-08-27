using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashTransactions;

public sealed class ListPettyCashTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPettyCashTransactionsQuery, Result<IReadOnlyList<PettyCashTransactionDto>>>
{
    public async Task<Result<IReadOnlyList<PettyCashTransactionDto>>> Handle(ListPettyCashTransactionsQuery request, CancellationToken cancellationToken)
    {
        var transactions = await dbContext.PettyCashTransactions.AsNoTracking()
            .Where(t => t.FundId == request.FundId)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Number)
            .ToListAsync(cancellationToken);

        var accountIds = transactions.SelectMany(t => new[] { t.ExpenseAccountId, t.CounterpartyAccountId })
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = transactions.Select(t => new PettyCashTransactionDto(
            t.Id, t.Number, t.FundId, t.Type.ToString(), t.Amount, t.TransactionDate, t.Description,
            t.ExpenseAccountId, t.ExpenseAccountId is { } expenseId ? accountsById[expenseId].Code : null, t.ExpenseAccountId is { } expenseId2 ? accountsById[expenseId2].Name : null,
            t.CounterpartyAccountId, t.CounterpartyAccountId is { } counterpartyId ? accountsById[counterpartyId].Code : null, t.CounterpartyAccountId is { } counterpartyId2 ? accountsById[counterpartyId2].Name : null,
            t.JournalEntryId, t.ReplenishmentTransactionId,
            t.Type == PettyCashTransactionType.Expense && t.ReplenishmentTransactionId == null))
            .ToList();

        return Result.Success<IReadOnlyList<PettyCashTransactionDto>>(dtos);
    }
}
