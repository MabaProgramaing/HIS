using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;

public sealed record CancelCycleCountCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:cycle-counts:write";
}
