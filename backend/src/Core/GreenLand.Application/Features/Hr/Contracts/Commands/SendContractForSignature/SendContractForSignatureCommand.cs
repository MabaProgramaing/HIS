using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.SendContractForSignature;

public sealed record SendContractForSignatureCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
