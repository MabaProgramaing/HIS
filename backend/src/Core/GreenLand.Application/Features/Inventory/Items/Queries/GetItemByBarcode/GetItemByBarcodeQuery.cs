using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;

namespace GreenLand.Application.Features.Inventory.Items.Queries.GetItemByBarcode;

public sealed record GetItemByBarcodeQuery(string Barcode) : IQuery<Result<ItemDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:items:read";
}
