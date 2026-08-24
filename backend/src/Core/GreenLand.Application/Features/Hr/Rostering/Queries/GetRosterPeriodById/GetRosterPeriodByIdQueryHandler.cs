using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.GetRosterPeriodById;

public sealed class GetRosterPeriodByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRosterPeriodByIdQuery, Result<RosterPeriodDto>>
{
    public async Task<Result<RosterPeriodDto>> Handle(GetRosterPeriodByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from p in dbContext.RosterPeriods.AsNoTracking()
            where p.Id == request.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new RosterPeriodDto(p.Id, p.OrgUnitId, u.Name, p.PeriodStart, p.PeriodEnd, p.Status.ToString(), p.PublishedAt, p.LockedAt, p.ClosedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<RosterPeriodDto>(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
