namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §132's Inventory Cost vs Expense classification of an additional charge.</summary>
public enum LandedCostTreatment
{
    /// <summary>Part of what the goods cost: allocated across the received lines and capitalised into their
    /// unit cost, so it reaches cost of goods sold when the stock is used rather than when the bill arrives.</summary>
    InventoryCost = 1,

    /// <summary>A period cost of the purchase that does not belong in stock value (a broker's service fee,
    /// say). Posted straight to an expense account and never allocated.</summary>
    Expense = 2,
}
