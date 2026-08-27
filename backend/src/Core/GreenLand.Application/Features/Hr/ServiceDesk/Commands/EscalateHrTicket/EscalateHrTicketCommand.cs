using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.EscalateHrTicket;

public sealed record EscalateHrTicketCommand(Guid Id, string Reason) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
