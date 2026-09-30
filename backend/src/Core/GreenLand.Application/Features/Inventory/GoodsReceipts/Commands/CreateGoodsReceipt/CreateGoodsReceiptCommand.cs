using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

/// <summary>
/// One received batch. A purchase-order line may appear on several of these when the delivery
/// arrives split across lots with different expiry dates (spec §6.7); the handler sums them for the
/// over-receipt check so the split is invisible to the purchase order.
///
/// Quantity is entered either directly in the item's base UOM (Quantity) or in cartons
/// (QuantityInCartons), never both -- the handler converts cartons to base UOM using the item's
/// Item.UnitsPerCarton, and rejects the line if a carton quantity is given for an item with no
/// conversion factor defined. BonusQuantity is the portion of the receipt that is free-of-charge
/// bonus stock; it is included in the over-receipt check against OrderedQuantity + line.BonusQuantity.
/// </summary>
public sealed record CreateGoodsReceiptLineInput(
    Guid PurchaseOrderLineId,
    decimal? Quantity = null,
    decimal? QuantityInCartons = null,
    decimal? BonusQuantity = null,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null,
    DateOnly? ManufacturingDate = null,
    Guid? ManufacturerId = null,
    string? CountryOfOrigin = null,
    Guid? LocationId = null,
    decimal? UnitCost = null);

/// <summary>A problem observed at the dock, recorded together with the receipt (spec §6.7, §14.2).</summary>
public sealed record CreateGoodsReceiptDiscrepancyInput(
    ReceiptDiscrepancyType Type,
    string Description,
    int? LineIndex = null,
    decimal? ExpectedQuantity = null,
    decimal? ActualQuantity = null,
    decimal? DamagedQuantity = null,
    decimal? RecordedTemperatureCelsius = null);

public sealed record CreateGoodsReceiptCommand(
    Guid PurchaseOrderId,
    string? ReferenceNumber,
    IReadOnlyList<CreateGoodsReceiptLineInput> Lines,
    string? DeliveryNoteNumber = null,
    string? InvoiceReference = null,
    Guid? ReceivingLocationId = null,
    PackageCondition PackageCondition = PackageCondition.Intact,
    string? PackageConditionNote = null,
    decimal? RecordedTemperatureCelsius = null,
    bool? ColdChainIntact = null,
    string? Notes = null,
    IReadOnlyList<CreateGoodsReceiptDiscrepancyInput>? Discrepancies = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:goods-receipts:write";

    public string EntityName => "GoodsReceipt";

    public Guid DocumentId => PurchaseOrderId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}
