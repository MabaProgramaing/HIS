using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;

namespace GreenLand.Application.Features.Hr.EmployeePreferences.Queries.GetOrgUnitEmployeePreferences;

/// <summary>
/// The admin-facing read side of spec §162's Employee Preferences: lets a roster planner see what every
/// currently-assigned employee of a department has submitted before building that department's next
/// <c>RosterPeriod</c> -- gated on the same <c>hr:rostering:read</c> permission as every other roster-planning
/// read, since that is exactly who this is for. Purely informational: nothing here is wired into
/// <c>RosterConflictDetector</c> or any automatic scheduling decision.
/// </summary>
public sealed record GetOrgUnitEmployeePreferencesQuery(Guid OrgUnitId) : IQuery<Result<List<EmployeePreferenceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
