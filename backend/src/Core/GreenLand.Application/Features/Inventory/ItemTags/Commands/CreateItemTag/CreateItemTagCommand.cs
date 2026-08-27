using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;

public sealed record CreateItemTagCommand(string Name, string? ArabicName = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:item-tags:write";
}
