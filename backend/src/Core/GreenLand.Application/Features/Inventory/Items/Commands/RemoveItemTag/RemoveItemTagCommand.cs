using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Items.Commands.RemoveItemTag;

public sealed record RemoveItemTagCommand(Guid ItemId, Guid TagId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:item-tags:write";

    public string EntityName => "Item";

    public string? EntityId => ItemId.ToString();

    public string? Summary => $"Tag {TagId} removed from item {ItemId}";
}
