using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;

namespace GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeById;

public sealed record GetCommitteeByIdQuery(Guid Id) : IQuery<Result<CommitteeDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:read";
}
