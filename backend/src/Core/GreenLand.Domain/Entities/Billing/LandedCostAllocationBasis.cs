namespace GreenLand.Domain.Entities.Billing;

/// <summary>How an inventory-cost charge is shared across the received lines (spec §131).</summary>
public enum LandedCostAllocationBasis
{
    /// <summary>In proportion to the units received.</summary>
    Quantity = 1,

    /// <summary>In proportion to each line's shipped weight -- the usual basis for freight.</summary>
    Weight = 2,

    /// <summary>In proportion to each line's supplier value (quantity x unit cost) -- the usual basis for
    /// customs duty and insurance, which are levied on value.</summary>
    Value = 3,

    /// <summary>In proportion to each line's shipped volume -- freight charged by space rather than weight.</summary>
    Volume = 4,

    /// <summary>In proportion to a factor stated per line, for splits no physical measure captures.</summary>
    Custom = 5,
}
