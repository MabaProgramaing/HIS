using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeMeetings;

public sealed record ListCommitteeMeetingsQuery(
    Guid? CommitteeId = null, CommitteeMeetingStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CommitteeMeetingDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:read";
}
