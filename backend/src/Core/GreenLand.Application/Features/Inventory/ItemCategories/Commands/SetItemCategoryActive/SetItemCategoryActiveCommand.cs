using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.SetItemCategoryActive;

public sealed record SetItemCategoryActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:item-categories:write";

    public string EntityName => "ItemCategory";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Item category {Id} {(IsActive ? "activated" : "deactivated")}";
}
