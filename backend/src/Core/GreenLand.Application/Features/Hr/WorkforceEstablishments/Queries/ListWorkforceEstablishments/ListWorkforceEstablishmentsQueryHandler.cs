using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceEstablishments.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Queries.ListWorkforceEstablishments;

public sealed class ListWorkforceEstablishmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkforceEstablishmentsQuery, Result<PagedResult<WorkforceEstablishmentDto>>>
{
    public async Task<Result<PagedResult<WorkforceEstablishmentDto>>> Handle(
        ListWorkforceEstablishmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WorkforceEstablishments.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(w => w.FacilityId == request.FacilityId);

        if (request.OrgUnitId is not null)
            query = query.Where(w => w.OrgUnitId == request.OrgUnitId);

        if (!request.IncludeInactive)
            query = query.Where(w => w.IsActive);

        var joined =
            from w in query
            join f in dbContext.Facilities.AsNoTracking() on w.FacilityId equals f.Id
            join u in dbContext.OrgUnits.AsNoTracking() on w.OrgUnitId equals u.Id
            join j in dbContext.Jobs.AsNoTracking() on w.JobId equals j.Id
            orderby u.Name, j.Name, w.Id
            select new { w, FacilityName = f.Name, OrgUnitName = u.Name, JobName = j.Name };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        // Batch-count filled positions per (Facility, OrgUnit, Job) rather than one query per row.
        var filledCounts = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Status == PositionStatus.Filled)
            .GroupBy(p => new { p.FacilityId, p.OrgUnitId, p.JobId })
            .Select(g => new { g.Key.FacilityId, g.Key.OrgUnitId, g.Key.JobId, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var items = page
            .Select(row =>
            {
                var filled = filledCounts.FirstOrDefault(c =>
                    c.FacilityId == row.w.FacilityId && c.OrgUnitId == row.w.OrgUnitId && c.JobId == row.w.JobId);

                return new WorkforceEstablishmentDto(
                    row.w.Id, row.w.FacilityId, row.FacilityName, row.w.OrgUnitId, row.OrgUnitName, row.w.JobId, row.JobName,
                    row.w.ApprovedHeadcount, filled?.Count ?? 0, row.w.BudgetedSalaryTotal, row.w.EffectiveFrom, row.w.EffectiveTo,
                    row.w.IsActive, row.w.CreatedAt);
            })
            .ToList();

        return Result.Success(new PagedResult<WorkforceEstablishmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
