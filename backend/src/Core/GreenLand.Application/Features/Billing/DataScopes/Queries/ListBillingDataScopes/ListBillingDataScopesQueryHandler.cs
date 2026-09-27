using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.DataScopes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.DataScopes.Queries.ListBillingDataScopes;

public sealed class ListBillingDataScopesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBillingDataScopesQuery, Result<IReadOnlyList<BillingDataScopeDto>>>
{
    public async Task<Result<IReadOnlyList<BillingDataScopeDto>>> Handle(ListBillingDataScopesQuery request, CancellationToken cancellationToken)
    {
        var scopes = await dbContext.BillingDataScopes.AsNoTracking().ToListAsync(cancellationToken);

        var branchesById = await dbContext.Branches.AsNoTracking()
            .Where(b => scopes.Select(s => s.BranchId).Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => (b.Code, b.Name), cancellationToken);

        var companiesById = await dbContext.Companies.AsNoTracking()
            .Where(c => scopes.Select(s => s.CompanyId).Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => (c.Code, c.Name), cancellationToken);

        var dtos = scopes
            .Select(s => new BillingDataScopeDto(
                s.Id, s.UserId,
                s.BranchId, s.BranchId is { } branchId && branchesById.TryGetValue(branchId, out var branch) ? branch.Code : null,
                s.BranchId is { } bId && branchesById.TryGetValue(bId, out var b2) ? b2.Name : null,
                s.CompanyId, s.CompanyId is { } companyId && companiesById.TryGetValue(companyId, out var company) ? company.Code : null,
                s.CompanyId is { } cId && companiesById.TryGetValue(cId, out var c2) ? c2.Name : null))
            .ToList();

        return Result.Success<IReadOnlyList<BillingDataScopeDto>>(dtos);
    }
}
