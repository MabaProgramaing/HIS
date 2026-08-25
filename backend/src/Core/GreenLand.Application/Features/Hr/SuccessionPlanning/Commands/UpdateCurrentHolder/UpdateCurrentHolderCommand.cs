using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateCurrentHolder;

public sealed record UpdateCurrentHolderCommand(Guid Id, Guid? CurrentHolderEmployeeId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
