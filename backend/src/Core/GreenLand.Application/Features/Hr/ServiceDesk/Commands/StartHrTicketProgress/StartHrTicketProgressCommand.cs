using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.StartHrTicketProgress;

public sealed record StartHrTicketProgressCommand(Guid Id) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
