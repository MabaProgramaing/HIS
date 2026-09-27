namespace GreenLand.Domain.Entities.Billing;

public enum LandedCostAllocationStatus
{
    /// <summary>Charges and measures recorded; nothing has touched stock value or the ledger yet.</summary>
    Draft = 1,

    /// <summary>Capitalised into the receipt lines' cost and journalled. Final.</summary>
    Posted = 2,

    Cancelled = 3,

    /// <summary>Posted, then taken back by a reversing entry (a charge entered in error, or a shipment re-costed): the
    /// landed cost no longer sits in the batches' cost, and the accruals it raised are released.</summary>
    Reversed = 4,
}
