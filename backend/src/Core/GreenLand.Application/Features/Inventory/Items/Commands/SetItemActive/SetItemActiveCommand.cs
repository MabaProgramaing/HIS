using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Items.Commands.SetItemActive;

public sealed record SetItemActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:items:write";

    public string EntityName => "Item";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Item {Id} {(IsActive ? "activated" : "deactivated")}";
}
