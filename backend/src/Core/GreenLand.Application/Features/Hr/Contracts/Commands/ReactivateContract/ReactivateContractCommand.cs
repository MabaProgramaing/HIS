using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ReactivateContract;

public sealed record ReactivateContractCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
