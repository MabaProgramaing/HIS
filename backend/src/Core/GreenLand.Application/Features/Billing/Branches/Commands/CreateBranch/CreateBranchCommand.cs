using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Branches.Commands.CreateBranch;

public sealed record CreateBranchCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:branches:write";
}
