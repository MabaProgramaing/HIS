using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.ReviseSchedulingPolicy;

/// <summary>Creates a brand-new <see cref="Domain.Entities.Hr.SchedulingPolicy"/> row effective from
/// <see cref="EffectiveFrom"/> rather than mutating <paramref name="PreviousPolicyId"/> -- a roster period
/// already published under the old rule keeps whatever conflicts it was checked against at the time.</summary>
public sealed record ReviseSchedulingPolicyCommand(Guid PreviousPolicyId, DateOnly EffectiveFrom, decimal MinimumRestHours, int MaxConsecutiveDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:scheduling-policies:write";
}
