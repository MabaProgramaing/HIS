using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffDirectory.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffDirectory.Queries.SearchStaffDirectory;

public sealed class SearchStaffDirectoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchStaffDirectoryQuery, Result<PagedResult<StaffDirectoryEntryDto>>>
{
    public async Task<Result<PagedResult<StaffDirectoryEntryDto>>> Handle(SearchStaffDirectoryQuery request, CancellationToken cancellationToken)
    {
        // Only currently-active employees belong in a live staff directory -- a terminated employee isn't
        // "staff" any more, regardless of how long their historical record stays on file.
        var query = dbContext.Employees.AsNoTracking().Where(e => e.IsActive);

        if (request.OrgUnitId is not null)
        {
            var orgUnitId = request.OrgUnitId.Value;
            query = query.Where(e => dbContext.Positions.Any(p => p.Id == e.CurrentPositionId && p.OrgUnitId == orgUnitId));
        }

        if (request.JobId is not null)
        {
            var jobId = request.JobId.Value;
            query = query.Where(e => dbContext.Positions.Any(p => p.Id == e.CurrentPositionId && p.JobId == jobId));
        }

        if (request.FacilityId is not null)
        {
            var facilityId = request.FacilityId.Value;
            query = query.Where(e => dbContext.Positions.Any(p => p.Id == e.CurrentPositionId && p.FacilityId == facilityId));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(e =>
                e.EmployeeNumber.Contains(search) || e.Name.FirstName.Contains(search) || e.Name.LastName.Contains(search)
                || dbContext.Positions.Any(p => p.Id == e.CurrentPositionId && dbContext.Jobs.Any(j => j.Id == p.JobId && j.Name.Contains(search))));
        }

        var projected =
            from e in query
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id into jobs
            from j in jobs.DefaultIfEmpty()
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            orderby e.Name.FirstName, e.Name.LastName, e.Id
            select new StaffDirectoryEntryDto(
                e.Id, e.EmployeeNumber, e.Name.FirstName + " " + e.Name.LastName,
                j != null ? j.Name : null, u.Id, u.Name, f.Name, e.WorkEmail);

        var totalCount = await projected.CountAsync(cancellationToken);

        var items = await projected
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<StaffDirectoryEntryDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
