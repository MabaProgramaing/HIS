using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.TerminateContract;

public sealed record TerminateContractCommand(Guid Id, DateOnly TerminationDate, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
