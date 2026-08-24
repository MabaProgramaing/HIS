using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CallBack.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.CallBack.Queries.ListCallBackEvents;

public sealed record ListCallBackEventsQuery(Guid? EmployeeId, CallBackStatus? Status)
    : IQuery<Result<List<CallBackEventDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:call-back:read";
}
