using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterRequirements;

public sealed record ListRosterRequirementsQuery(Guid? OrgUnitId, bool IncludeInactive) : IQuery<Result<IReadOnlyList<RosterRequirementDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
