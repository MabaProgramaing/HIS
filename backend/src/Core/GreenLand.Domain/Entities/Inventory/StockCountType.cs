namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The kinds of stock count in spec §23.1. These describe how the scope was chosen rather than how
/// the count behaves -- the execution rules in §23.2 are the same for all of them.
/// </summary>
public enum StockCountType
{
    /// <summary>Everything in the warehouse, usually at a financial period end.</summary>
    FullInventoryCount = 1,

    /// <summary>A recurring slice, so the whole store gets covered over time without ever closing.</summary>
    CycleCount = 2,

    /// <summary>An unscheduled check, typically prompted by a suspicion rather than a schedule.</summary>
    SpotCount = 3,

    /// <summary>Everything in named storage locations.</summary>
    LocationCount = 4,

    /// <summary>Everything in a category, or a named list of items.</summary>
    CategoryCount = 5,
}
