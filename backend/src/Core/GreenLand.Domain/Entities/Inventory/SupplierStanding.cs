namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A supplier's commercial standing (spec §26.1). Ordered from least to most restrictive so a
/// caller can reason about severity.
/// </summary>
public enum SupplierStanding
{
    /// <summary>Normal. May be ordered from without restriction.</summary>
    Approved = 1,

    /// <summary>
    /// May still be ordered from, but the restriction is on record -- typically a quality or
    /// delivery problem being worked through rather than a reason to stop buying.
    /// </summary>
    Restricted = 2,

    /// <summary>Temporarily barred from new orders, pending resolution.</summary>
    Suspended = 3,

    /// <summary>Permanently barred.</summary>
    Blacklisted = 4,
}
