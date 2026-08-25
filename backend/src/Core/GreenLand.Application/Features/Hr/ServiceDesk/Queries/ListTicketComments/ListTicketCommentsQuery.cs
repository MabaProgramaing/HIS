using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListTicketComments;

public sealed record ListTicketCommentsQuery(Guid TicketId) : IQuery<Result<List<TicketCommentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:read";
}
