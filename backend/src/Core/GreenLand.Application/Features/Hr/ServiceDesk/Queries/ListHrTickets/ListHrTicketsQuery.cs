using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListHrTickets;

public sealed record ListHrTicketsQuery(
    Guid? EmployeeId = null,
    Guid? AssignedAgentEmployeeId = null,
    TicketCategory? Category = null,
    TicketStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<HrTicketDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:read";
}
