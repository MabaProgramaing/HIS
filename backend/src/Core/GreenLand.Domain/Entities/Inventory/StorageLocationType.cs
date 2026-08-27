namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Functional classification of a storage location (spec §8.2). Stock in a location whose type is
/// not <see cref="Normal"/> or <see cref="Cold"/> is generally excluded from Available quantity —
/// the availability model (P48) applies the exclusion by StockStatus, and the location type drives
/// the status a movement into it lands in.
/// </summary>
public enum StorageLocationType
{
    Normal = 1,
    Cold = 2,
    Controlled = 3,
    Quarantine = 4,
    Damaged = 5,
    Expired = 6,
    ReturnsHolding = 7,
    RecallHolding = 8,
    InTransit = 9,
    Staging = 10,
}
