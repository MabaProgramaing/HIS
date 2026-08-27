using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;

namespace GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeMeetingById;

public sealed record GetCommitteeMeetingByIdQuery(Guid Id) : IQuery<Result<CommitteeMeetingDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:read";
}
