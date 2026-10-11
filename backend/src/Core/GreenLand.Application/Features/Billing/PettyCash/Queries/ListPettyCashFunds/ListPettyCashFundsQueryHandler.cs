using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashFunds;

public sealed class ListPettyCashFundsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPettyCashFundsQuery, Result<IReadOnlyList<PettyCashFundDto>>>
{
    public async Task<Result<IReadOnlyList<PettyCashFundDto>>> Handle(ListPettyCashFundsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PettyCashFunds.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(f => f.IsActive);

        if (request.CompanyId is { } companyId)
            query = query.Where(f => f.CompanyId == companyId);

        var funds = await query.OrderBy(f => f.Code).ToListAsync(cancellationToken);

        var fundAccountIds = funds.Select(f => f.FundAccountId).Distinct().ToList();
        var fundAccountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => fundAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var dtos = funds.Select(f => new PettyCashFundDto(
            f.Id, f.Code, f.Name, f.CustodianName, f.FundAccountId,
            fundAccountsById[f.FundAccountId].Code, fundAccountsById[f.FundAccountId].Name, f.ImprestAmount, f.IsActive, f.CompanyId))
            .ToList();

        return Result.Success<IReadOnlyList<PettyCashFundDto>>(dtos);
    }
}
