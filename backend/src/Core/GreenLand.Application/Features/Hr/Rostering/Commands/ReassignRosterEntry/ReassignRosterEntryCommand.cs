using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.ReassignRosterEntry;

public sealed record ReassignRosterEntryCommand(Guid Id, Guid? EmployeeId, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
