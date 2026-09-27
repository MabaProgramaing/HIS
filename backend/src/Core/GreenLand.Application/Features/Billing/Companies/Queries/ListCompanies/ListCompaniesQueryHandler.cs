using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Companies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Companies.Queries.ListCompanies;

public sealed class ListCompaniesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompaniesQuery, Result<IReadOnlyList<CompanyDto>>>
{
    public async Task<Result<IReadOnlyList<CompanyDto>>> Handle(ListCompaniesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Companies.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new CompanyDto(x.Id, x.Code, x.Name, x.IsActive, x.ReportingCurrencyCode))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CompanyDto>>(items);
    }
}
