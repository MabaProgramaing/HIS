using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>One line of an <see cref="InventoryAdjustment"/> — the spec §24.1 mandatory data for a single correction.</summary>
public sealed class InventoryAdjustmentLine : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid? LocationId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public StockStatus StockStatus { get; private set; }

    public decimal BeforeQuantity { get; private set; }

    public decimal AfterQuantity { get; private set; }

    public decimal DifferenceQuantity => AfterQuantity - BeforeQuantity;

    public string ReasonCode { get; private set; } = null!;

    public decimal? ValueImpact { get; private set; }

    public string? Note { get; private set; }

    private InventoryAdjustmentLine()
    {
    }

    public static InventoryAdjustmentLine Create(
        Guid itemId, Guid? locationId, Guid? stockLotId, StockStatus stockStatus,
        decimal beforeQuantity, decimal afterQuantity, string reasonCode, decimal? valueImpact, string? note)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(reasonCode))
            throw new ArgumentException("Reason code is required.", nameof(reasonCode));

        if (beforeQuantity < 0 || afterQuantity < 0)
            throw new ArgumentException("Quantities cannot be negative.");

        if (beforeQuantity == afterQuantity)
            throw new ArgumentException("An adjustment line must change the quantity.");

        return new InventoryAdjustmentLine
        {
            ItemId = itemId,
            LocationId = locationId,
            StockLotId = stockLotId,
            StockStatus = stockStatus,
            BeforeQuantity = beforeQuantity,
            AfterQuantity = afterQuantity,
            ReasonCode = reasonCode.Trim(),
            ValueImpact = valueImpact,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }
}
