using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.StartSafetyIncidentInvestigation;

public sealed record StartSafetyIncidentInvestigationCommand(Guid Id, Guid InvestigatorId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:write";
}
