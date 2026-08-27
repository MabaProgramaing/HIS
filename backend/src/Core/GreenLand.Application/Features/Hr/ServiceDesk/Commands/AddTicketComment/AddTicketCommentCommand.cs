using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.AddTicketComment;

public sealed record AddTicketCommentCommand(Guid TicketId, Guid? AuthorEmployeeId, string AuthorName, string Body)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
