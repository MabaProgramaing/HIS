using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;

public sealed record CreateItemCategoryCommand(string Code, string Name, string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:item-categories:write";
}
