using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Which batch should leave the shelf first (spec §17.1).</summary>
public enum PickingStrategy
{
    /// <summary>First expired, first out. The default for anything with an expiry date.</summary>
    Fefo = 1,

    /// <summary>First in, first out — oldest receipt first. For stock that does not expire.</summary>
    Fifo = 2,

    /// <summary>No automatic suggestion; the picker names the batch. For serial-tracked or patient-specific stock.</summary>
    SpecificLot = 3,
}

/// <summary>
/// Configures which batch the system proposes, and how much shelf life it must have left
/// (spec §17.1, §18.2).
///
/// Scope is deliberately hierarchical rather than a single global setting: a hospital runs FEFO on
/// pharmaceuticals and FIFO on consumables, and a satellite store may need a longer minimum shelf
/// life than the main pharmacy because its stock turns over more slowly. The most specific matching
/// policy wins — item category plus warehouse beats category alone, which beats warehouse alone,
/// which beats the facility-wide default.
/// </summary>
public sealed class PickingStrategyPolicy : AuditableEntity
{
    /// <summary>Null means the policy is not restricted to one category.</summary>
    public Guid? ItemCategoryId { get; private set; }

    /// <summary>Null means the policy is not restricted to one warehouse.</summary>
    public Guid? WarehouseId { get; private set; }

    /// <summary>Null means the policy is not restricted to one facility.</summary>
    public Guid? FacilityId { get; private set; }

    public PickingStrategy Strategy { get; private set; }

    /// <summary>
    /// Days of shelf life a batch must still have to be proposed (spec §18.2). Null means no minimum:
    /// anything not yet expired is fair game. Zero would mean the same thing but says it deliberately.
    /// </summary>
    public int? MinimumShelfLifeDays { get; private set; }

    /// <summary>
    /// When true, a batch below the minimum is refused outright rather than merely flagged. Hospitals
    /// differ on this: a ward may legitimately use short-dated stock today, while a store shipping to
    /// a remote site cannot.
    /// </summary>
    public bool BlockBelowMinimumShelfLife { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string? Notes { get; private set; }

    private PickingStrategyPolicy()
    {
    }

    public static PickingStrategyPolicy Create(
        PickingStrategy strategy,
        Guid? itemCategoryId = null,
        Guid? warehouseId = null,
        Guid? facilityId = null,
        int? minimumShelfLifeDays = null,
        bool blockBelowMinimumShelfLife = false,
        string? notes = null)
    {
        if (minimumShelfLifeDays is < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumShelfLifeDays), "Minimum shelf life cannot be negative.");

        return new PickingStrategyPolicy
        {
            Strategy = strategy,
            ItemCategoryId = itemCategoryId,
            WarehouseId = warehouseId,
            FacilityId = facilityId,
            MinimumShelfLifeDays = minimumShelfLifeDays,
            BlockBelowMinimumShelfLife = blockBelowMinimumShelfLife,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    /// <summary>
    /// How narrowly this policy is scoped. Used to pick a winner when several match: a policy naming
    /// both a category and a warehouse describes a more deliberate decision than a blanket default,
    /// so it takes precedence.
    /// </summary>
    public int Specificity =>
        (ItemCategoryId is null ? 0 : 4) + (WarehouseId is null ? 0 : 2) + (FacilityId is null ? 0 : 1);

    /// <summary>True when this policy's scope covers the given item category and warehouse.</summary>
    public bool Matches(Guid itemCategoryId, Guid warehouseId, Guid? facilityId) =>
        IsActive
        && (ItemCategoryId is null || ItemCategoryId == itemCategoryId)
        && (WarehouseId is null || WarehouseId == warehouseId)
        && (FacilityId is null || FacilityId == facilityId);

    public void Update(
        PickingStrategy strategy,
        int? minimumShelfLifeDays,
        bool blockBelowMinimumShelfLife,
        string? notes)
    {
        if (minimumShelfLifeDays is < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumShelfLifeDays), "Minimum shelf life cannot be negative.");

        Strategy = strategy;
        MinimumShelfLifeDays = minimumShelfLifeDays;
        BlockBelowMinimumShelfLife = blockBelowMinimumShelfLife;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    /// <summary>
    /// The fallback when no policy matches (spec §17.1): FEFO with no minimum shelf life. FEFO rather
    /// than FIFO because getting it wrong on expiry-controlled stock causes waste and a patient-safety
    /// problem, whereas getting it wrong on non-expiring stock costs nothing.
    /// </summary>
    public static PickingStrategyPolicy Default() => new()
    {
        Strategy = PickingStrategy.Fefo,
        MinimumShelfLifeDays = null,
        BlockBelowMinimumShelfLife = false,
        IsActive = true,
    };
}
