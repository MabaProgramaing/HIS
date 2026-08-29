using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Queries.ListRecordRetentionPolicies;

public sealed record ListRecordRetentionPoliciesQuery(RecordRetentionCategory? Category = null, Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<RecordRetentionPolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:record-retention-policies:read";
}
