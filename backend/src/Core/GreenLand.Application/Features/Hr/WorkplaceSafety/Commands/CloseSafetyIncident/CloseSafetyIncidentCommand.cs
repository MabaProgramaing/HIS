using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.CloseSafetyIncident;

public sealed record CloseSafetyIncidentCommand(Guid Id, string? ClosureNotes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:write";
}
