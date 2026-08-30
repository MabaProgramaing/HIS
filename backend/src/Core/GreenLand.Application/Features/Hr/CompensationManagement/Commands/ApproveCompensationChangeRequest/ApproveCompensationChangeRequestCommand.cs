using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;

public sealed record ApproveCompensationChangeRequestCommand(Guid Id, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:compensation:write";
}
