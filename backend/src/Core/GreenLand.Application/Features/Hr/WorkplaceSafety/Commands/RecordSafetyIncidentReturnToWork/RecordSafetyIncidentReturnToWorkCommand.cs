using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentReturnToWork;

public sealed record RecordSafetyIncidentReturnToWorkCommand(Guid Id, DateOnly ReturnToWorkDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:write";
}
