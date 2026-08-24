using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;

public sealed record ApprovePrivilegeRequestStageCommand(Guid PrivilegeRequestId, Guid ApproverId, string? Comments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
