using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Roster;

/// <summary>Roster periods for every org unit at least one direct report currently sits in (a team can span more than one org unit).</summary>
public sealed record MssListTeamRosterPeriodsQuery : IQuery<Result<List<RosterPeriodDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamRosterPeriodsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamRosterPeriodsQuery, Result<List<RosterPeriodDto>>>
{
    public async Task<Result<List<RosterPeriodDto>>> Handle(MssListTeamRosterPeriodsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<RosterPeriodDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var orgUnitIds = await (
            from e in dbContext.Employees.AsNoTracking()
            where teamIds.Contains(e.Id)
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select p.OrgUnitId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var items = await (
            from rp in dbContext.RosterPeriods.AsNoTracking()
            where orgUnitIds.Contains(rp.OrgUnitId)
            join u in dbContext.OrgUnits.AsNoTracking() on rp.OrgUnitId equals u.Id
            orderby rp.PeriodStart descending
            select new RosterPeriodDto(rp.Id, rp.OrgUnitId, u.Name, rp.PeriodStart, rp.PeriodEnd, rp.Status.ToString(), rp.PublishedAt, rp.LockedAt, rp.ClosedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
