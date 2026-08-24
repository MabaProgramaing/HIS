using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntryChangeLogs;

public sealed record ListRosterEntryChangeLogsQuery(Guid RosterEntryId) : IQuery<Result<List<RosterEntryChangeLogDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
