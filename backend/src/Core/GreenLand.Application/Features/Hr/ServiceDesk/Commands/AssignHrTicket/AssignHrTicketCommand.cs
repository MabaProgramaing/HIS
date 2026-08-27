using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.AssignHrTicket;

public sealed record AssignHrTicketCommand(Guid Id, Guid AgentEmployeeId) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
