using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class WarehouseLocation : AuditableEntity
{
    public Guid WarehouseId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; }

    private WarehouseLocation()
    {
    }

    public static WarehouseLocation Create(Guid warehouseId, string code, string name, string? arabicName = null)
    {
        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Location code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        return new WarehouseLocation
        {
            WarehouseId = warehouseId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Location name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
