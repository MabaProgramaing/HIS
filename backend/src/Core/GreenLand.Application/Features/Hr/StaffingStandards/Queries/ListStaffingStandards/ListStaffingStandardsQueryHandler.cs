using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingStandards.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Queries.ListStaffingStandards;

public sealed class ListStaffingStandardsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListStaffingStandardsQuery, Result<PagedResult<StaffingStandardDto>>>
{
    public async Task<Result<PagedResult<StaffingStandardDto>>> Handle(
        ListStaffingStandardsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.StaffingStandards.AsNoTracking();

        if (request.OrgUnitId is not null)
            query = query.Where(s => s.OrgUnitId == request.OrgUnitId);

        if (request.JobId is not null)
            query = query.Where(s => s.JobId == request.JobId);

        if (request.MetricType is not null)
            query = query.Where(s => s.MetricType == request.MetricType);

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var joined =
            from s in query
            join u in dbContext.OrgUnits.AsNoTracking() on s.OrgUnitId equals u.Id
            join j in dbContext.Jobs.AsNoTracking() on s.JobId equals j.Id
            orderby u.Name, j.Name, s.Id
            select new StaffingStandardDto(
                s.Id, s.OrgUnitId, u.Name, s.JobId, j.Name, s.MetricType.ToString(), s.WorkloadUnitsPerStaff,
                s.EffectiveFrom, s.EffectiveTo, s.IsActive, s.CreatedAt);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<StaffingStandardDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
