namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// How a movement's unit cost was arrived at (spec §25.1). Recorded on the transaction so a
/// valuation can explain its own numbers rather than asking the reader to assume a method.
/// </summary>
public enum CostMethod
{
    /// <summary>The running weighted average for the item in that warehouse at the time of posting.</summary>
    WeightedAverage = 1,

    /// <summary>Cost of the oldest remaining layer, where the organisation values on FIFO (spec §25.1).</summary>
    Fifo = 2,

    /// <summary>The price actually paid on the receipt that brought this quantity in.</summary>
    ReceiptCost = 3,
}
