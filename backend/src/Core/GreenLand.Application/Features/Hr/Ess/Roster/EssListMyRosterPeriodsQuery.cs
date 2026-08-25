using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterPeriods;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Ess.Roster;

/// <summary>Roster periods for the caller's own org unit that have actually been published to staff -- Draft/Review/Approval periods are HR-internal and never surfaced here.</summary>
public sealed record EssListMyRosterPeriodsQuery : IQuery<Result<IReadOnlyList<RosterPeriodDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyRosterPeriodsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyRosterPeriodsQuery, Result<IReadOnlyList<RosterPeriodDto>>>
{
    private static readonly RosterPeriodStatus[] VisibleStatuses =
        [RosterPeriodStatus.Published, RosterPeriodStatus.Modified, RosterPeriodStatus.Locked, RosterPeriodStatus.Closed];

    public async Task<Result<IReadOnlyList<RosterPeriodDto>>> Handle(EssListMyRosterPeriodsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<IReadOnlyList<RosterPeriodDto>>(employeeResult.FirstError);

        var orgUnitId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == employeeResult.Value.CurrentPositionId)
            .Select(p => (Guid?)p.OrgUnitId)
            .FirstOrDefaultAsync(cancellationToken);

        if (orgUnitId is null)
            return Result.Success<IReadOnlyList<RosterPeriodDto>>([]);

        var result = await new ListRosterPeriodsQueryHandler(dbContext).Handle(new ListRosterPeriodsQuery(orgUnitId, null), cancellationToken);

        if (result.IsFailure)
            return result;

        IReadOnlyList<RosterPeriodDto> visible = result.Value.Where(p => VisibleStatuses.Contains(Enum.Parse<RosterPeriodStatus>(p.Status))).ToList();

        return Result.Success(visible);
    }
}
