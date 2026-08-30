using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A set of items handled as one line but stocked as components (spec §11.1) — a suture kit, a
/// dressing pack. "Logical" is the operative word: the kit is not itself stocked, so issuing one
/// deducts each component from its own balance and keeps each component's own lot traceability.
/// A kit that were stocked as a single SKU would lose exactly that, which is unacceptable for
/// anything implanted or expiring.
/// </summary>
public sealed class LogicalKit : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string? Notes { get; private set; }

    private readonly List<KitComponent> _components = [];

    public IReadOnlyCollection<KitComponent> Components => _components.AsReadOnly();

    private LogicalKit()
    {
    }

    public static LogicalKit Create(string code, string name, string? arabicName = null, string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new LogicalKit
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    public KitComponent AddComponent(Guid itemId, decimal quantity, Guid uomId, bool isMandatory = true, string? note = null)
    {
        if (_components.Any(c => c.ItemId == itemId))
            throw new InvalidOperationException("That item is already a component of this kit; adjust the existing line instead.");

        var component = KitComponent.Create(itemId, quantity, uomId, isMandatory, note);
        _components.Add(component);

        return component;
    }

    public void RemoveComponent(Guid componentId)
    {
        var component = _components.FirstOrDefault(c => c.Id == componentId)
                        ?? throw new InvalidOperationException("That component is not part of this kit.");

        _components.Remove(component);
    }

    public void Update(string name, string? arabicName, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}

/// <summary>One item inside a kit, with the quantity a single kit contains (spec §11.1).</summary>
public sealed class KitComponent : AuditableEntity
{
    public Guid LogicalKitId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>How many of this item are in one kit.</summary>
    public decimal Quantity { get; private set; }

    public Guid UomId { get; private set; }

    /// <summary>
    /// False for a component the kit can be assembled without. An optional component still explodes
    /// into demand, but a shortage of one does not make the kit unavailable.
    /// </summary>
    public bool IsMandatory { get; private set; }

    public string? Note { get; private set; }

    private KitComponent()
    {
    }

    internal static KitComponent Create(Guid itemId, decimal quantity, Guid uomId, bool isMandatory, string? note)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (uomId == Guid.Empty)
            throw new ArgumentException("Unit of measure is required.", nameof(uomId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Component quantity must be positive.");

        return new KitComponent
        {
            ItemId = itemId,
            Quantity = quantity,
            UomId = uomId,
            IsMandatory = isMandatory,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }
}
