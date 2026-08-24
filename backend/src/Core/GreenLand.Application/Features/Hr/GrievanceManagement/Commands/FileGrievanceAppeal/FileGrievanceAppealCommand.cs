using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievanceAppeal;

public sealed record FileGrievanceAppealCommand(Guid GrievanceId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:write";
}
