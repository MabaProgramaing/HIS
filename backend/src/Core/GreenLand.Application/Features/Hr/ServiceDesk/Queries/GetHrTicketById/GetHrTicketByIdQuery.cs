using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.GetHrTicketById;

public sealed record GetHrTicketByIdQuery(Guid Id) : IQuery<Result<HrTicketDto>>, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:read";
}
