using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterConflicts;

public sealed record ListRosterConflictsQuery(Guid RosterPeriodId, bool IncludeResolved) : IQuery<Result<List<RosterConflictDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
