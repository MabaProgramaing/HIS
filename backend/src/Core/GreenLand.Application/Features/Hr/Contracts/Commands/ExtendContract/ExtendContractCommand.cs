using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ExtendContract;

public sealed record ExtendContractCommand(Guid Id, DateOnly NewEndDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:write";
}
