using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A lightweight, optional label attachable to any number of items to aid search/filter (e.g.
/// "Cold Chain", "High Value"). Unlike <see cref="ItemCategory"/>, a tag has no code -- it is
/// purely a name-based labeling aid, not a mandatory classification, so the extra code field would
/// only add friction with no benefit.
/// </summary>
public sealed class ItemTag : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; }

    private ItemTag()
    {
    }

    public static ItemTag Create(string name, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tag name is required.", nameof(name));

        return new ItemTag
        {
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? arabicName)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tag name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
