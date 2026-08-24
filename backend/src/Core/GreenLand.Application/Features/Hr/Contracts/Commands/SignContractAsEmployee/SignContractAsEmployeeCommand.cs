using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SignContractAsEmployee;

public sealed record SignContractAsEmployeeCommand(Guid Id, string SignedBy) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
