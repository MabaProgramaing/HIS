using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;

namespace GreenLand.Application.Features.Inventory.Items.Queries.GetItemById;

public sealed record GetItemByIdQuery(Guid Id) : IQuery<Result<ItemDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:items:read";
}
