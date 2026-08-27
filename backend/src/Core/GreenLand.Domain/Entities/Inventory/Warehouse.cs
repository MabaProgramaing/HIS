using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class Warehouse : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; }

    public WarehouseType Type { get; private set; }

    public string? AddressLine1 { get; private set; }

    public string? AddressLine2 { get; private set; }

    public string? City { get; private set; }

    public string? Region { get; private set; }

    public string? ManagerName { get; private set; }

    public string? ManagerContact { get; private set; }

    public string? CapacityNotes { get; private set; }

    public bool IsDepartmentDestination { get; private set; }

    /// <summary>
    /// The hospital facility this warehouse belongs to (spec §8.1). References the HR-owned
    /// <c>Facility</c> by id only — Inventory does not duplicate the facility record (spec §32.3).
    /// Nullable: warehouses created before multi-facility support have none until assigned.
    /// </summary>
    public Guid? FacilityId { get; private set; }

    private Warehouse()
    {
    }

    public static Warehouse Create(
        string code,
        string name,
        WarehouseType type = WarehouseType.MainWarehouse,
        string? arabicName = null,
        string? addressLine1 = null,
        string? addressLine2 = null,
        string? city = null,
        string? region = null,
        string? managerName = null,
        string? managerContact = null,
        string? capacityNotes = null,
        bool isDepartmentDestination = false,
        Guid? facilityId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Warehouse code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Warehouse name is required.", nameof(name));

        return new Warehouse
        {
            FacilityId = facilityId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true,
            Type = type,
            AddressLine1 = string.IsNullOrWhiteSpace(addressLine1) ? null : addressLine1.Trim(),
            AddressLine2 = string.IsNullOrWhiteSpace(addressLine2) ? null : addressLine2.Trim(),
            City = string.IsNullOrWhiteSpace(city) ? null : city.Trim(),
            Region = string.IsNullOrWhiteSpace(region) ? null : region.Trim(),
            ManagerName = string.IsNullOrWhiteSpace(managerName) ? null : managerName.Trim(),
            ManagerContact = string.IsNullOrWhiteSpace(managerContact) ? null : managerContact.Trim(),
            CapacityNotes = string.IsNullOrWhiteSpace(capacityNotes) ? null : capacityNotes.Trim(),
            IsDepartmentDestination = isDepartmentDestination
        };
    }

    public void Update(
        string name,
        WarehouseType type = WarehouseType.MainWarehouse,
        string? arabicName = null,
        string? addressLine1 = null,
        string? addressLine2 = null,
        string? city = null,
        string? region = null,
        string? managerName = null,
        string? managerContact = null,
        string? capacityNotes = null,
        bool isDepartmentDestination = false,
        Guid? facilityId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Warehouse name is required.", nameof(name));

        FacilityId = facilityId;
        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Type = type;
        AddressLine1 = string.IsNullOrWhiteSpace(addressLine1) ? null : addressLine1.Trim();
        AddressLine2 = string.IsNullOrWhiteSpace(addressLine2) ? null : addressLine2.Trim();
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        Region = string.IsNullOrWhiteSpace(region) ? null : region.Trim();
        ManagerName = string.IsNullOrWhiteSpace(managerName) ? null : managerName.Trim();
        ManagerContact = string.IsNullOrWhiteSpace(managerContact) ? null : managerContact.Trim();
        CapacityNotes = string.IsNullOrWhiteSpace(capacityNotes) ? null : capacityNotes.Trim();
        IsDepartmentDestination = isDepartmentDestination;
    }

    /// <summary>
    /// Targeted update for the manager contact fields only -- used by the small
    /// UpdateWarehouseManagerCommand so correcting a phone number after staff turnover doesn't require
    /// round-tripping every other warehouse field through the full Update method.
    /// </summary>
    public void UpdateManagerContact(string? managerName, string? managerContact)
    {
        ManagerName = string.IsNullOrWhiteSpace(managerName) ? null : managerName.Trim();
        ManagerContact = string.IsNullOrWhiteSpace(managerContact) ? null : managerContact.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
