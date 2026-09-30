using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.DTOs;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Queries.ListEndOfServicePolicies;
[CrossFacilityByDesign(
    "Admin-managed master data keyed by facility. An HR administrator configuring the estate needs to see every site's, and FacilityId is the selector for which site is being configured rather than a filter concealing the others.")]

public sealed record ListEndOfServicePoliciesQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<EndOfServicePolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:end-of-service-policies:read";
}
