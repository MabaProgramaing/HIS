namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Which way value moved, and why — the piece a finance consumer needs and
/// <see cref="Events.Inventory.InventoryCostPostedDomainEvent"/> did not previously carry.
///
/// Without this a consumer sees a positive quantity and a unit cost for both a receipt and an issue,
/// and cannot tell a debit from a credit. <see cref="Absorbed"/> is kept distinct from
/// <see cref="Received"/> because they post differently: a purchase brings new value into the
/// business, whereas the receiving leg of an internal transfer only moves value that is already
/// there, and posting it as a purchase would inflate both stock and payables.
/// </summary>
public enum InventoryCostDirection
{
    /// <summary>Value entering on a purchase — the cost is newly incurred.</summary>
    Received = 1,

    /// <summary>Value leaving: an issue, consumption, disposal or the outbound leg of a transfer.</summary>
    Issued = 2,

    /// <summary>Value returning at a cost established elsewhere — an internal transfer in, or a return to store.</summary>
    Absorbed = 3,
}
