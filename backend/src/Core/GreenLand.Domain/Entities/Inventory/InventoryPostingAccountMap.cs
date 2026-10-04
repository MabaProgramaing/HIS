using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Which side of the business a stock movement's value lands on.</summary>
public enum InventoryPostingPurpose
{
    /// <summary>Stock on hand — the balance-sheet asset every movement debits or credits.</summary>
    InventoryAsset = 1,

    /// <summary>Goods received not invoiced: the accrued payable a receipt creates before the invoice arrives.</summary>
    GoodsReceivedNotInvoiced = 2,

    /// <summary>Where the value of consumed or issued stock is expensed.</summary>
    ConsumptionExpense = 3,

    /// <summary>Write-offs — disposal, expiry, destruction.</summary>
    WriteOffExpense = 4,

    /// <summary>Gains and losses from count variances and adjustments.</summary>
    AdjustmentVariance = 5,

    /// <summary>Cost of goods sold (spec §26-27): what goods delivered to customers cost. Optional -- with no
    /// mapping, sales deliveries cost to <see cref="ConsumptionExpense"/> as they did before it existed.</summary>
    CostOfGoodsSold = 6,
}

/// <summary>
/// Maps an inventory posting purpose onto a real account in the chart of accounts, optionally per
/// facility.
///
/// Inventory deliberately does not know account codes. It knows that a disposal is a write-off and a
/// receipt creates an accrued payable; which ledger account those land in is a finance decision that
/// differs per hospital and per facility, so it is configuration rather than code.
///
/// A null <see cref="FacilityId"/> is the fallback used when a facility has no mapping of its own —
/// the same shape as <see cref="Hr.NumberingSequence"/>, so there is one convention for
/// "configured centrally, overridable per site" rather than two.
/// </summary>
public sealed class InventoryPostingAccountMap : AuditableEntity
{
    public InventoryPostingPurpose Purpose { get; private set; }

    /// <summary>Null means this is the fallback that applies wherever no facility-specific row exists.</summary>
    public Guid? FacilityId { get; private set; }

    public Guid AccountId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private InventoryPostingAccountMap()
    {
    }

    public static InventoryPostingAccountMap Create(InventoryPostingPurpose purpose, Guid accountId, Guid? facilityId = null)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("A posting map needs an account.", nameof(accountId));

        return new InventoryPostingAccountMap
        {
            Purpose = purpose,
            AccountId = accountId,
            FacilityId = facilityId,
        };
    }

    public void PointAt(Guid accountId)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("A posting map needs an account.", nameof(accountId));

        AccountId = accountId;
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
