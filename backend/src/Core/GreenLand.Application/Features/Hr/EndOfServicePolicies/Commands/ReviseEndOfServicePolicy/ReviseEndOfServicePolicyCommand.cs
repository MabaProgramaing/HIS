using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.ReviseEndOfServicePolicy;

/// <summary>Replaces the old in-place <c>UpdateEndOfServicePolicyCommand</c> (P1 gap-analysis finding:
/// policy versioning). Creates a brand-new <see cref="Domain.Entities.Hr.EndOfServicePolicy"/> row
/// effective from <see cref="EffectiveFrom"/> rather than mutating <see cref="PreviousPolicyId"/> --
/// a settlement already calculated for a past date keeps resolving the rate that applied then.</summary>
public sealed record ReviseEndOfServicePolicyCommand(Guid PreviousPolicyId, DateOnly EffectiveFrom, decimal DaysPerYear)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:end-of-service-policies:write";
}
