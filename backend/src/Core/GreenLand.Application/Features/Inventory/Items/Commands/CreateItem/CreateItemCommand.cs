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
    Guid? ManufacturerId = null,
    GreenLand.Domain.Entities.Inventory.ItemType Type = GreenLand.Domain.Entities.Inventory.ItemType.Consumable,
    string? Gtin = null,
    string? UdiDeviceIdentifier = null,
    GreenLand.Domain.Entities.Inventory.UdiIssuingAgency? UdiIssuingAgency = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:items:write";

    public string EntityName => "Item";

    public string? Summary => $"Item {Code} created";
}
