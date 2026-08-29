using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.CreateSchedulingPolicy;

/// <summary><paramref name="FacilityId"/> null means a company-wide policy, matching
/// <see cref="Domain.Entities.Hr.LeavePolicy"/>'s own convention.</summary>
public sealed record CreateSchedulingPolicyCommand(Guid? FacilityId, DateOnly EffectiveFrom, decimal MinimumRestHours, int MaxConsecutiveDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:scheduling-policies:write";
}
