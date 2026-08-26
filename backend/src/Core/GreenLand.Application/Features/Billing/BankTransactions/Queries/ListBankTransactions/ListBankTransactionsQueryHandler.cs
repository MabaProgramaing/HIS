using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankTransactions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankTransactions.Queries.ListBankTransactions;

public sealed class ListBankTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBankTransactionsQuery, Result<IReadOnlyList<BankTransactionDto>>>
{
    public async Task<Result<IReadOnlyList<BankTransactionDto>>> Handle(ListBankTransactionsQuery request, CancellationToken cancellationToken)
    {
        var transactions = await dbContext.BankTransactions.AsNoTracking()
            .Where(t => t.BankAccountId == request.BankAccountId)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Number)
            .ToListAsync(cancellationToken);

        var counterpartyIds = transactions.Select(t => t.CounterpartyAccountId).Distinct().ToList();
        var counterpartiesById = await dbContext.Accounts.AsNoTracking()
            .Where(a => counterpartyIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = transactions.Select(t => new BankTransactionDto(
            t.Id, t.Number, t.BankAccountId, t.Type.ToString(), t.Amount, t.TransactionDate, t.Description,
            t.CounterpartyAccountId, counterpartiesById[t.CounterpartyAccountId].Code, counterpartiesById[t.CounterpartyAccountId].Name, t.JournalEntryId))
            .ToList();

        return Result.Success<IReadOnlyList<BankTransactionDto>>(dtos);
    }
}
