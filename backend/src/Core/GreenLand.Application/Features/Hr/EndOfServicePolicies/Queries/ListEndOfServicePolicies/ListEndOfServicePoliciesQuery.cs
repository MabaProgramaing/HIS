using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.DTOs;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Queries.ListEndOfServicePolicies;

public sealed record ListEndOfServicePoliciesQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<EndOfServicePolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:end-of-service-policies:read";
}
