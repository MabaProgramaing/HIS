using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;

public sealed record CreateHrTicketCommand(
    Guid EmployeeId, TicketCategory Category, TicketPriority Priority, string Subject, string Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:service-desk:write";
}
