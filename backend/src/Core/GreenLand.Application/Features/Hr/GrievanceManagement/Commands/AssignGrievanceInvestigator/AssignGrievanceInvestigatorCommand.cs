using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AssignGrievanceInvestigator;

public sealed record AssignGrievanceInvestigatorCommand(Guid GrievanceId, Guid InvestigatorId, DateOnly? SlaDueDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:write";
}
