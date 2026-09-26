using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Items.Commands.UpdateItem;

public sealed record UpdateItemCommand(
    Guid Id,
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
    GreenLand.Domain.Entities.Inventory.ItemType? Type = null,
    string? Gtin = null,
    string? UdiDeviceIdentifier = null,
    GreenLand.Domain.Entities.Inventory.UdiIssuingAgency? UdiIssuingAgency = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:items:write";

    public string EntityName => "Item";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Item {Id} updated";
}
