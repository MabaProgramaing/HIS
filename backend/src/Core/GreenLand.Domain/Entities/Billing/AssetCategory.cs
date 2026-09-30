using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Top-level classification for a <see cref="FixedAsset"/> (spec §36 Asset Categories), e.g.
/// "IT Equipment", "Vehicles", "Buildings". <see cref="AssetClass"/> is the finer-grained
/// classification within one category the spec separately lists.</summary>
public sealed class AssetCategory : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private AssetCategory()
    {
    }

    public static AssetCategory Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Asset category code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset category name is required.", nameof(name));

        return new AssetCategory
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
