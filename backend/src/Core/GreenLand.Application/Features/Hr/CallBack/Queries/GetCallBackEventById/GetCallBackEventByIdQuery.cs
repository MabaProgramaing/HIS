using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CallBack.DTOs;

namespace GreenLand.Application.Features.Hr.CallBack.Queries.GetCallBackEventById;

public sealed record GetCallBackEventByIdQuery(Guid Id) : IQuery<Result<CallBackEventDto>>, IRequirePermission
{
    public string PermissionCode => "hr:call-back:read";
}
