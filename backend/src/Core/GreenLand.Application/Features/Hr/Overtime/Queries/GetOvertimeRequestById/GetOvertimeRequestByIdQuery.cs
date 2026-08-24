using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;

namespace GreenLand.Application.Features.Hr.Overtime.Queries.GetOvertimeRequestById;

public sealed record GetOvertimeRequestByIdQuery(Guid Id) : IQuery<Result<OvertimeRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:overtime:read";
}
