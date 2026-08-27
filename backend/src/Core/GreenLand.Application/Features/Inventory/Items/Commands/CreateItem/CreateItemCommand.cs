using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;

public sealed record CreateItemCommand(
    string Code,
    string Name,
    Guid CategoryId,
    Guid BaseUomId,
    string? ArabicName,
    string? Description,
    bool LotTrackingRequired,
    bool ExpiryTrackingRequired,
    decimal? MinQuantity,
    string? Barcode,
    decimal? UnitsPerCarton = null,
    bool SerialTrackingRequired = false,
    Guid? ManufacturerId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:items:write";
}
