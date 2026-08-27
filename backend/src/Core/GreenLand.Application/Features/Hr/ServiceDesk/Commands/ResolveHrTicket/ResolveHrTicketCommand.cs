using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.ResolveHrTicket;

public sealed record ResolveHrTicketCommand(Guid Id, string ResolutionNotes) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
