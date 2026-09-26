using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Facilities.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Facilities.Queries.ListFacilities;

public sealed class ListFacilitiesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFacilitiesQuery, Result<PagedResult<FacilityDto>>>
{
    public async Task<Result<PagedResult<FacilityDto>>> Handle(ListFacilitiesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Facilities.AsNoTracking();

        if (request.OrganizationId is not null)
            query = query.Where(f => f.OrganizationId == request.OrganizationId);

        if (!request.IncludeInactive)
            query = query.Where(f => f.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(f => f.Code.Contains(search) || f.Name.Contains(search));
        }

        // OrderBy must run before the DTO-record projection below — EF Core cannot translate an
        // ORDER BY that references a constructed record's property (see 2026-08-24 HR progress notes).
        var joined = query
            .Join(dbContext.Organizations.AsNoTracking(), f => f.OrganizationId, o => o.Id, (f, o) => new { Facility = f, OrganizationName = o.Name })
            .OrderBy(x => x.Facility.Name).ThenBy(x => x.Facility.Id);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new FacilityDto(
                x.Facility.Id,
                x.Facility.OrganizationId,
                x.OrganizationName,
                x.Facility.Code,
                x.Facility.Name,
                x.Facility.ArabicName,
                x.Facility.Type.ToString(),
                x.Facility.Country,
                x.Facility.City,
                x.Facility.Address,
                x.Facility.TimeZone,
                x.Facility.Currency,
                x.Facility.IsActive,
                x.Facility.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<FacilityDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
