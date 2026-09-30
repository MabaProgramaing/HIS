using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One <see cref="TaxCode"/> within a <see cref="TaxGroup"/> (spec §39 Tax Groups/Multiple
/// Taxes), in the order it was added (<see cref="SortOrder"/>) -- the order compounding (spec §39
/// Compound Taxes) applies in. <see cref="IsCompound"/> means this member's own tax is calculated on
/// the taxable base plus every earlier member's own tax amount, not the plain base every non-compound
/// member uses.</summary>
public sealed class TaxGroupMember : AuditableEntity
{
    public Guid TaxGroupId { get; private set; }

    public Guid TaxCodeId { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsCompound { get; private set; }

    private TaxGroupMember()
    {
    }

    internal static TaxGroupMember Create(Guid taxCodeId, int sortOrder, bool isCompound)
    {
        if (taxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code is required.", nameof(taxCodeId));

        return new TaxGroupMember
        {
            TaxCodeId = taxCodeId,
            SortOrder = sortOrder,
            IsCompound = isCompound
        };
    }

    internal void AssignToGroup(Guid taxGroupId) => TaxGroupId = taxGroupId;
}
