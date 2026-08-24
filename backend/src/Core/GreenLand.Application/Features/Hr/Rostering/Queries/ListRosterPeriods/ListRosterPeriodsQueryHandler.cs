using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterPeriods;

public sealed class ListRosterPeriodsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRosterPeriodsQuery, Result<IReadOnlyList<RosterPeriodDto>>>
{
    public async Task<Result<IReadOnlyList<RosterPeriodDto>>> Handle(ListRosterPeriodsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RosterPeriods.AsNoTracking();

        if (request.OrgUnitId is not null)
            query = query.Where(p => p.OrgUnitId == request.OrgUnitId);

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        var items = await (
            from p in query
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            orderby p.PeriodStart descending
            select new RosterPeriodDto(p.Id, p.OrgUnitId, u.Name, p.PeriodStart, p.PeriodEnd, p.Status.ToString(), p.PublishedAt, p.LockedAt, p.ClosedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RosterPeriodDto>>(items);
    }
}
