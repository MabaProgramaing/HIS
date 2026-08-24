using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ActivateContract;

public sealed record ActivateContractCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
