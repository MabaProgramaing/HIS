using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.SetItemTagActive;

public sealed record SetItemTagActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:item-tags:write";

    public string EntityName => "ItemTag";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Item tag {Id} {(IsActive ? "activated" : "deactivated")}";
}
