using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Cheques.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Cheques.Queries.ListCheques;

public sealed class ListChequesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListChequesQuery, Result<IReadOnlyList<ChequeDto>>>
{
    public async Task<Result<IReadOnlyList<ChequeDto>>> Handle(ListChequesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Cheques.AsNoTracking();

        if (request.BankAccountId is { } bankAccountId)
            query = query.Where(c => c.BankAccountId == bankAccountId);

        if (request.Direction is not null && Enum.TryParse<ChequeDirection>(request.Direction, out var direction))
            query = query.Where(c => c.Direction == direction);

        var cheques = await query.OrderByDescending(c => c.IssueDate).ThenByDescending(c => c.Number).ToListAsync(cancellationToken);

        var bankAccountIds = cheques.Select(c => c.BankAccountId).Distinct().ToList();
        var bankAccountsById = await dbContext.BankAccounts.AsNoTracking()
            .Where(a => bankAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var offsetAccountIds = cheques.Select(c => c.OffsetAccountId).Distinct().ToList();
        var offsetAccountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => offsetAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = cheques.Select(c => new ChequeDto(
            c.Id, c.Number, c.ChequeNumber, c.Direction.ToString(), c.BankAccountId, bankAccountsById[c.BankAccountId].Code, bankAccountsById[c.BankAccountId].Name,
            c.CounterpartyName, c.Amount, c.IssueDate, c.DueDate, c.OffsetAccountId, offsetAccountsById[c.OffsetAccountId].Code, offsetAccountsById[c.OffsetAccountId].Name,
            c.Description, c.Status.ToString(), c.JournalEntryId, c.ReversalJournalEntryId))
            .ToList();

        return Result.Success<IReadOnlyList<ChequeDto>>(dtos);
    }
}
