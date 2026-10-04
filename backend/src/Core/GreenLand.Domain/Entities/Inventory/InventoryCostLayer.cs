using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One purchase, and how much of it is still on the shelf — the thing FIFO costing needs and the
/// module did not have.
///
/// <see cref="CostMethod.Fifo"/> has been in the enum since costing was built and was never once
/// assigned, because there was nowhere to record that the first hundred units cost 2.00 and the next
/// hundred cost 2.40. <see cref="ItemCostState"/> keeps a running average, which by construction
/// forgets that distinction the moment it folds a receipt in.
///
/// Layers are consumed oldest-first. They do not replace <see cref="ItemCostState"/>: that remains
/// the authority on what stock is worth in total, and layers exist to answer the narrower question
/// of what price an outbound movement should carry when the organisation values on FIFO.
/// </summary>
public sealed class InventoryCostLayer : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>When this quantity arrived. The sort key that makes first-in first-out mean anything.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    public decimal UnitCost { get; private set; }

    public decimal QuantityReceived { get; private set; }

    /// <summary>What is left of this layer. Reaches zero and stays; the row is history, not a scratchpad.</summary>
    public decimal QuantityRemaining { get; private set; }

    public string CurrencyCode { get; private set; } = "ILS";

    /// <summary>
    /// The goods receipt batch this layer is the purchase of. Needed so a landed cost allocated to that batch
    /// later can raise this layer's cost rather than some other layer of the same item. Null for layers
    /// written before the link existed that could not be matched back to their receipt.
    /// </summary>
    public Guid? GoodsReceiptLineId { get; private set; }

    public bool IsExhausted => QuantityRemaining <= 0;

    private InventoryCostLayer()
    {
    }

    public static InventoryCostLayer Create(
        Guid itemId, Guid warehouseId, decimal quantity, decimal unitCost, DateTimeOffset receivedAt, string currencyCode,
        Guid? goodsReceiptLineId = null)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A cost layer needs a positive quantity.");

        if (unitCost < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        return new InventoryCostLayer
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            QuantityReceived = quantity,
            QuantityRemaining = quantity,
            UnitCost = unitCost,
            ReceivedAt = receivedAt,
            CurrencyCode = currencyCode,
            GoodsReceiptLineId = goodsReceiptLineId,
        };
    }

    /// <summary>
    /// Raises the layer's unit cost by a landed cost's per-unit share (spec §131), so what is left of it
    /// leaves the shelf at its full cost. Units already consumed went out at the old price and are not
    /// revisited here -- their part of the charge is posted to consumption by the allocation instead.
    /// </summary>
    public void RemoveLandedCost(decimal perUnit)
    {
        if (perUnit < 0 || perUnit > UnitCost)
            throw new ArgumentOutOfRangeException(nameof(perUnit), "A reversed landed cost must lie between zero and what the goods cost.");

        UnitCost -= perUnit;
    }

    public void AddLandedCost(decimal perUnit)
    {
        if (perUnit < 0)
            throw new ArgumentOutOfRangeException(nameof(perUnit), "A landed cost cannot reduce what the goods cost.");

        UnitCost += perUnit;
    }

    /// <summary>
    /// Takes what it can from this layer and reports what it took, so the caller can carry the
    /// remainder to the next one.
    /// </summary>
    public decimal Consume(decimal quantity)
    {
        if (quantity <= 0)
            return 0m;

        var taken = Math.Min(QuantityRemaining, quantity);
        QuantityRemaining -= taken;

        return taken;
    }

    /// <summary>Puts quantity back, for a reversal or a return against this layer.</summary>
    public void Restore(decimal quantity)
    {
        if (quantity <= 0)
            return;

        QuantityRemaining = Math.Min(QuantityReceived, QuantityRemaining + quantity);
    }
}
