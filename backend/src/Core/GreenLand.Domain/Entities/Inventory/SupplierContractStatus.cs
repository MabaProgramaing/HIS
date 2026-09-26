namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Lifecycle of a supplier contract (spec §27.2).</summary>
public enum SupplierContractStatus
{
    /// <summary>Being prepared. Never priced against.</summary>
    Draft = 1,

    /// <summary>Signed and in force, subject to its effective dates.</summary>
    Active = 2,

    /// <summary>
    /// Ended early. Spec §27.3 requires expired contracts to remain historically accessible but never
    /// be treated as active, so this is a state rather than a delete -- a PO raised last year must
    /// still be able to explain the price it was raised at.
    /// </summary>
    Terminated = 3,
}
