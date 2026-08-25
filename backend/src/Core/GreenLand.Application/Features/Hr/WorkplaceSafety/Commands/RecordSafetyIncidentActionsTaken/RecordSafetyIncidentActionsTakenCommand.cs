using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentActionsTaken;

public sealed record RecordSafetyIncidentActionsTakenCommand(Guid Id, string RootCause, string CorrectiveActions, string? PreventiveActions)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:write";
}
