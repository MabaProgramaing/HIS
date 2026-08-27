namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The tier of a storage location in the Facility → Warehouse → Zone → Rack → Shelf → Bin hierarchy
/// (spec §8.1). A location's parent must be one tier shallower (a Shelf's parent is a Rack).
/// <see cref="Logical"/> covers a location that is not a physical bin at all — a holding area
/// modelled as a single location.
/// </summary>
public enum StorageLocationLevel
{
    Zone = 1,
    Rack = 2,
    Shelf = 3,
    Bin = 4,
    Logical = 5,
}
