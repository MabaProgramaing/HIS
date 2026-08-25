using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CompleteCycleCount;

public sealed record CompleteCycleCountCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public string EntityName => "CycleCount";

    public string? EntityId => Id.ToString();
}
