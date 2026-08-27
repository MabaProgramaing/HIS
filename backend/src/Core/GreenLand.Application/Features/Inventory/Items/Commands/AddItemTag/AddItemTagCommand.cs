using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Items.Commands.AddItemTag;

/// <summary>
/// Attaches one tag to one item. Re-attaching an already-attached tag succeeds as a no-op (see
/// <see cref="GreenLand.Domain.Entities.Inventory.Item.AddTag"/>) rather than failing, since a tag
/// is purely a labeling aid and this is the more forgiving behavior for that use case.
/// </summary>
public sealed record AddItemTagCommand(Guid ItemId, Guid TagId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:item-tags:write";
}
