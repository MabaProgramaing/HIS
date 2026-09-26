using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;

public sealed record UpdateItemCategoryCommand(Guid Id, string Name, string? ArabicName) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:item-categories:write";

    public string EntityName => "ItemCategory";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Item category {Id} updated";
}
