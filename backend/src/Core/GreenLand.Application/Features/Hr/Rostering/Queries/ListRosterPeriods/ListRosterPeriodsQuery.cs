using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterPeriods;

public sealed record ListRosterPeriodsQuery(Guid? OrgUnitId, RosterPeriodStatus? Status) : IQuery<Result<IReadOnlyList<RosterPeriodDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
