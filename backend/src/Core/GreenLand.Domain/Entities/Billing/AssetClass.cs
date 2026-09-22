using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>The finer-grained classification within one <see cref="AssetCategory"/> a
/// <see cref="FixedAsset"/> can carry (spec §36 Asset Classes), e.g. category "IT Equipment" ->
/// class "Laptops". Always belongs to exactly one category, unlike <see cref="CostCenter"/>'s own
/// optional parent.</summary>
public sealed class AssetClass : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public Guid AssetCategoryId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private AssetClass()
    {
    }

    public static AssetClass Create(string code, string name, Guid assetCategoryId)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Asset class code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset class name is required.", nameof(name));

        if (assetCategoryId == Guid.Empty)
            throw new ArgumentException("Asset category is required.", nameof(assetCategoryId));

        return new AssetClass
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            AssetCategoryId = assetCategoryId
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
