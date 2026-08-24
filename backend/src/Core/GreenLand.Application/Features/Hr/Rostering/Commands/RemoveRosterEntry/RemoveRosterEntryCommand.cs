using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.RemoveRosterEntry;

public sealed record RemoveRosterEntryCommand(Guid Id, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
