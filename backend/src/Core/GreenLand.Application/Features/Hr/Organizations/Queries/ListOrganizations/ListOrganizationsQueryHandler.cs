using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Organizations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Organizations.Queries.ListOrganizations;

public sealed class ListOrganizationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOrganizationsQuery, Result<PagedResult<OrganizationDto>>>
{
    public async Task<Result<PagedResult<OrganizationDto>>> Handle(ListOrganizationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Organizations.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(o => o.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(o => o.Code.Contains(search) || o.Name.Contains(search));
        }

        query = query.OrderBy(o => o.Name).ThenBy(o => o.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(o => new OrganizationDto(o.Id, o.Code, o.Name, o.ArabicName, o.LegalName, o.Country, o.IsActive, o.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<OrganizationDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
