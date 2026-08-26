using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Accounts.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Accounts.Queries.ListAccounts;

public sealed class ListAccountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAccountsQuery, Result<IReadOnlyList<AccountDto>>>
{
    public async Task<Result<IReadOnlyList<AccountDto>>> Handle(ListAccountsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Accounts.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(a => a.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(a => a.Code.Contains(search) || a.Name.Contains(search));
        }

        // NormalBalance is derived in C# from Type (not a mapped column, see AccountConfiguration),
        // so it's computed after materializing -- EF can't translate a client-side property getter
        // into the SQL projection below.
        var accounts = await query
            .OrderBy(a => a.Code)
            .Select(a => new { a.Id, a.Code, a.Name, a.Type, a.IsPostingAccount, a.ParentAccountId, a.IsActive, a.IsCashAccount, a.CashFlowCategory })
            .ToListAsync(cancellationToken);

        var dtos = accounts
            .Select(a => new AccountDto(
                a.Id, a.Code, a.Name, a.Type,
                a.Type is AccountType.Asset or AccountType.Expense ? NormalBalance.Debit : NormalBalance.Credit,
                a.IsPostingAccount, a.ParentAccountId, a.IsActive, a.IsCashAccount, a.CashFlowCategory))
            .ToList();

        return Result.Success<IReadOnlyList<AccountDto>>(dtos);
    }
}
