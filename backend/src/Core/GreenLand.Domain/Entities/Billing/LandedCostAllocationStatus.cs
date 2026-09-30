namespace GreenLand.Domain.Entities.Billing;

public enum LandedCostAllocationStatus
{
    /// <summary>Charges and measures recorded; nothing has touched stock value or the ledger yet.</summary>
    Draft = 1,

    /// <summary>Capitalised into the receipt lines' cost and journalled. Final.</summary>
    Posted = 2,

    Cancelled = 3,
}
