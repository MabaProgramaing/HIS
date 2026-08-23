using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class UnitOfMeasure : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private UnitOfMeasure()
    {
    }

    public static UnitOfMeasure Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("UOM code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("UOM name is required.", nameof(name));

        return new UnitOfMeasure
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            IsActive = true
        };
    }

    public void Deactivate() => IsActive = false;
}
