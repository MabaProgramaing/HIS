using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.CreateSchedulingPolicy;

/// <summary><paramref name="FacilityId"/> null means a company-wide policy, matching
/// <see cref="Domain.Entities.Hr.LeavePolicy"/>'s own convention.</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record CreateSchedulingPolicyCommand(Guid? FacilityId, DateOnly EffectiveFrom, decimal MinimumRestHours, int MaxConsecutiveDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:scheduling-policies:write";
}
