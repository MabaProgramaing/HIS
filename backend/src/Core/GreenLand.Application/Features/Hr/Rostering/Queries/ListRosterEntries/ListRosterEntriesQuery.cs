using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;

public sealed record ListRosterEntriesQuery(Guid RosterPeriodId) : IQuery<Result<List<RosterEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
