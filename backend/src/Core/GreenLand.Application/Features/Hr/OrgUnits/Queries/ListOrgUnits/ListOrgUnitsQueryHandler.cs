using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnits;

public sealed class ListOrgUnitsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOrgUnitsQuery, Result<PagedResult<OrgUnitDto>>>
{
    public async Task<Result<PagedResult<OrgUnitDto>>> Handle(ListOrgUnitsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OrgUnits.AsNoTracking().Where(u => u.FacilityId == request.FacilityId);

        if (request.ParentId is not null)
            query = query.Where(u => u.ParentId == request.ParentId);
        else if (request.RootsOnly)
            query = query.Where(u => u.ParentId == null);

        if (!request.IncludeInactive)
            query = query.Where(u => u.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(u => u.Code.Contains(search) || u.Name.Contains(search));
        }

        var projected =
            from u in query
            join f in dbContext.Facilities.AsNoTracking() on u.FacilityId equals f.Id
            join p in dbContext.OrgUnits.AsNoTracking() on u.ParentId equals p.Id into parents
            from p in parents.DefaultIfEmpty()
            join cc in dbContext.CostCenters.AsNoTracking() on u.CostCenterId equals cc.Id into costCenters
            from cc in costCenters.DefaultIfEmpty()
            join h in dbContext.Employees.AsNoTracking() on u.HeadEmployeeId equals h.Id into heads
            from h in heads.DefaultIfEmpty()
            orderby u.Name, u.Id
            select new OrgUnitDto(
                u.Id, u.FacilityId, f.Name, u.ParentId, p != null ? p.Name : null,
                u.Code, u.Name, u.ArabicName, u.Type.ToString(),
                u.CostCenterId, cc != null ? cc.Name : null, u.IsActive, u.CreatedAt,
                u.HeadEmployeeId, h != null ? h.Name.FirstName + " " + h.Name.LastName : null);

        var totalCount = await projected.CountAsync(cancellationToken);

        var items = await projected
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<OrgUnitDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
