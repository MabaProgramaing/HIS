using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeDecisions;

/// <summary>Filterable by meeting, or by the generic case reference (e.g. every committee decision ever
/// recorded against a given <c>PrivilegeRequest</c>) -- the same pair used to back Privileging's optional
/// <see cref="GreenLand.Domain.Entities.Hr.PrivilegeApproval.CommitteeDecisionId"/> link.</summary>
public sealed record ListCommitteeDecisionsQuery(
    Guid? CommitteeMeetingId = null, string? CaseReferenceType = null, Guid? CaseReferenceId = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CommitteeDecisionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:read";
}
