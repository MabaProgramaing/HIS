using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.FacilityBankAccounts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Queries.ListFacilityBankAccounts;

public sealed class ListFacilityBankAccountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFacilityBankAccountsQuery, Result<PagedResult<FacilityBankAccountDto>>>
{
    public async Task<Result<PagedResult<FacilityBankAccountDto>>> Handle(ListFacilityBankAccountsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.FacilityBankAccounts.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(a => a.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(a => a.IsActive);

        // OrderBy must run before the DTO-record projection below -- EF Core cannot translate an
        // ORDER BY that references a constructed record's property (see CostCenter's own precedent).
        var joined = query
            .Join(dbContext.Facilities.AsNoTracking(), a => a.FacilityId, f => f.Id, (a, f) => new { Account = a, FacilityName = f.Name })
            .OrderBy(x => x.FacilityName).ThenBy(x => x.Account.BankName).ThenBy(x => x.Account.Id);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new FacilityBankAccountDto(
                x.Account.Id, x.Account.FacilityId, x.FacilityName, x.Account.BankName, x.Account.AccountNumber,
                x.Account.Iban, x.Account.IsActive, x.Account.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<FacilityBankAccountDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
