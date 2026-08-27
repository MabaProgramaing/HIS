using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A storage location inside a warehouse. Locations form the Facility → Warehouse → Zone → Rack →
/// Shelf → Bin hierarchy (spec §8.1) via <see cref="ParentLocationId"/> (self-referential, always
/// within the same warehouse). Older rows created before the hierarchy existed have a null parent
/// and <see cref="StorageLocationLevel.Logical"/> level — still valid.
/// </summary>
public sealed class WarehouseLocation : AuditableEntity
{
    public Guid WarehouseId { get; private set; }

    public Guid? ParentLocationId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public StorageLocationType LocationType { get; private set; }

    public StorageLocationLevel Level { get; private set; }

    /// <summary>Optional capacity in the item's base unit — advisory, used to rank putaway suggestions (spec §8.3).</summary>
    public decimal? Capacity { get; private set; }

    /// <summary>Optional category this location is restricted to (spec §8.2). Null = any category.</summary>
    public Guid? AllowedCategoryId { get; private set; }

    public decimal? MinTemperatureCelsius { get; private set; }

    public decimal? MaxTemperatureCelsius { get; private set; }

    public string? SecurityClass { get; private set; }

    public bool IsActive { get; private set; }

    private WarehouseLocation()
    {
    }

    public static WarehouseLocation Create(
        Guid warehouseId,
        string code,
        string name,
        string? arabicName = null,
        Guid? parentLocationId = null,
        StorageLocationType locationType = StorageLocationType.Normal,
        StorageLocationLevel level = StorageLocationLevel.Logical,
        decimal? capacity = null,
        Guid? allowedCategoryId = null,
        decimal? minTemperatureCelsius = null,
        decimal? maxTemperatureCelsius = null,
        string? securityClass = null)
    {
        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Location code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        if (capacity is < 0)
            throw new ArgumentException("Capacity cannot be negative.", nameof(capacity));

        if (minTemperatureCelsius is { } min && maxTemperatureCelsius is { } max && min > max)
            throw new ArgumentException("Minimum temperature cannot exceed the maximum.", nameof(minTemperatureCelsius));

        return new WarehouseLocation
        {
            WarehouseId = warehouseId,
            ParentLocationId = parentLocationId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            LocationType = locationType,
            Level = level,
            Capacity = capacity,
            AllowedCategoryId = allowedCategoryId,
            MinTemperatureCelsius = minTemperatureCelsius,
            MaxTemperatureCelsius = maxTemperatureCelsius,
            SecurityClass = string.IsNullOrWhiteSpace(securityClass) ? null : securityClass.Trim(),
            IsActive = true,
        };
    }

    public void Update(
        string name,
        string? arabicName = null,
        StorageLocationType? locationType = null,
        StorageLocationLevel? level = null,
        decimal? capacity = null,
        Guid? allowedCategoryId = null,
        decimal? minTemperatureCelsius = null,
        decimal? maxTemperatureCelsius = null,
        string? securityClass = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        if (capacity is < 0)
            throw new ArgumentException("Capacity cannot be negative.", nameof(capacity));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        if (locationType is { } lt) LocationType = lt;
        if (level is { } lv) Level = lv;
        Capacity = capacity;
        AllowedCategoryId = allowedCategoryId;
        MinTemperatureCelsius = minTemperatureCelsius;
        MaxTemperatureCelsius = maxTemperatureCelsius;
        SecurityClass = string.IsNullOrWhiteSpace(securityClass) ? null : securityClass.Trim();
    }

    public void Reparent(Guid? parentLocationId) => ParentLocationId = parentLocationId;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
