using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Positions.DTOs;

namespace GreenLand.Application.Features.Hr.Positions.Queries.GetPositionById;

public sealed record GetPositionByIdQuery(Guid Id) : IQuery<Result<PositionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:positions:read";
}
