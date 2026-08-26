using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.UpdateItemTag;

public sealed record UpdateItemTagCommand(Guid Id, string Name) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:item-tags:write";
}
