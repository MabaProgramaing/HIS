using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievance;

public sealed record ResolveGrievanceCommand(Guid GrievanceId, string Outcome, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:write";
}
