using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommittees;

public sealed record ListCommitteesQuery(bool? IsActive = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CommitteeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:read";
}
