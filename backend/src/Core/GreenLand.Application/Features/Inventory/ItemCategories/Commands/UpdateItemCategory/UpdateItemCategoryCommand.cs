using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;

public sealed record UpdateItemCategoryCommand(Guid Id, string Name, string? ArabicName) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:item-categories:write";
}
