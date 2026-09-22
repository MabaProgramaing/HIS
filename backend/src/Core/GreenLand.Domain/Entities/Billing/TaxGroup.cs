using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named bundle of <see cref="TaxCode"/>s applied together as one unit (spec §39 Tax
/// Groups) -- e.g. a jurisdiction that charges both a federal and a local tax on the same sale.
/// Recording a transaction against the group (<c>RecordTaxGroupTransactionCommand</c>) applies every
/// member, in order, each posting its own independent Journal Entry exactly the way a single
/// <see cref="TaxCode"/> transaction already does -- a group is a convenience for applying several
/// tax codes at once, not a new kind of tax event, so nothing downstream that already reads
/// <see cref="TaxTransaction"/> (Tax Summary, Tax Reconciliation) needed to change.</summary>
public sealed class TaxGroup : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private readonly List<TaxGroupMember> _members = [];

    public IReadOnlyCollection<TaxGroupMember> Members => _members.AsReadOnly();

    private TaxGroup()
    {
    }

    public static TaxGroup Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Tax group code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tax group name is required.", nameof(name));

        return new TaxGroup
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    /// <summary>Appends a member after whatever is already in the group -- order is add-order, the
    /// same reasoning <see cref="Budget.AddLine"/> et al. use for their own append-only collections;
    /// a group's own membership doesn't change once transactions may already reference it, only grow.</summary>
    public TaxGroupMember AddMember(Guid taxCodeId, bool isCompound)
    {
        if (_members.Any(m => m.TaxCodeId == taxCodeId))
            throw new ArgumentException("This tax code is already a member of the group.", nameof(taxCodeId));

        var member = TaxGroupMember.Create(taxCodeId, _members.Count, isCompound);
        member.AssignToGroup(Id);
        _members.Add(member);
        return member;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
