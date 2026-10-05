using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A governed set of medicines that look alike or sound alike (spec §21; HIS-086).
///
/// The concept already carries a <c>LasaGroupItemId</c> from the catalogue, which says "this one is
/// confusable". That is a label. This is the governance around it: which medicines are confusable
/// <em>with each other</em>, how each is written to tell them apart, who approved that, and from
/// when — because a tall-man spelling is a local decision a committee signs, not a rendering trick a
/// screen applies on its own.
///
/// Per facility or enterprise-wide (null facility). Two hospitals in one group can genuinely differ:
/// one stocks both vinblastine and vincristine, the other only one of them and has nothing to
/// confuse it with.
/// </summary>
public sealed class LasaGroup : AuditableEntity
{
    private readonly List<LasaGroupMember> _members = [];

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Null = the enterprise-wide group.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>
    /// Who signed off the group and its tall-man spellings. Null while it is being drafted: a group
    /// nobody has approved renders no tall-man, because an unapproved spelling on a label is a new
    /// way to get it wrong.
    /// </summary>
    public Guid? ApprovedByUserId { get; private set; }

    public DateOnly? ApprovedOn { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Read-side navigation; members are written through <see cref="AddMember"/>.</summary>
    public IReadOnlyCollection<LasaGroupMember> Members => _members.AsReadOnly();

    private LasaGroup()
    {
    }

    public static LasaGroup Create(
        string code,
        string nameEn,
        DateOnly effectiveFrom,
        string? nameAr = null,
        Guid? facilityId = null,
        DateOnly? effectiveTo = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("An English name is required.", nameof(nameEn));

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("A group cannot end before it starts.", nameof(effectiveTo));

        return new LasaGroup
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            FacilityId = facilityId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Notes = Trimmed(notes),
            IsActive = true,
        };
    }

    /// <summary>
    /// Adds a medicine to the group, with the tall-man spelling for it. The spelling is stored as
    /// the committee wrote it -- <c>vinCRIStine</c>, <c>vinBLAStine</c> -- rather than computed,
    /// because which letters are capitalised is the decision, and a rule that guesses them produces
    /// a different answer for every list it has not seen.
    /// </summary>
    public LasaGroupMember AddMember(Guid medicationConceptId, string? tallManName = null, int displayOrder = 0)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        var existing = _members.FirstOrDefault(m => m.MedicationConceptId == medicationConceptId);

        if (existing is not null)
        {
            existing.SetTallManName(tallManName);
            existing.SetDisplayOrder(displayOrder);
            return existing;
        }

        var member = LasaGroupMember.Create(Id, medicationConceptId, tallManName, displayOrder);
        _members.Add(member);

        return member;
    }

    /// <summary>
    /// Rewrites the group's name, validity and notes, and withdraws any approval it had. The committee
    /// signed the group as it stood -- its members, their spellings and when it is in force -- so a
    /// revised group is a new decision: its tall-man spellings leave the screens until somebody signs
    /// again, rather than riding on a signature given to something else. The code and the facility are
    /// the group's identity and do not change; a different scope is a different group.
    /// </summary>
    public void Revise(string nameEn, DateOnly effectiveFrom, string? nameAr, DateOnly? effectiveTo, string? notes)
    {
        if (!IsActive)
            throw new InvalidOperationException("A retired group cannot be revised.");

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("An English name is required.", nameof(nameEn));

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("A group cannot end before it starts.", nameof(effectiveTo));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Notes = Trimmed(notes);
        ApprovedByUserId = null;
        ApprovedOn = null;
    }

    /// <summary>
    /// Signs off the group. Only from here does a tall-man spelling reach a screen or a label.
    /// </summary>
    public void Approve(Guid approvedByUserId, DateOnly approvedOn)
    {
        if (approvedByUserId == Guid.Empty)
            throw new ArgumentException("An approver is required.", nameof(approvedByUserId));

        if (_members.Count < 2)
            throw new InvalidOperationException("A look-alike group needs at least two medicines to be confusable.");

        ApprovedByUserId = approvedByUserId;
        ApprovedOn = approvedOn;
    }

    public void Deactivate(DateOnly on)
    {
        IsActive = false;
        EffectiveTo ??= on;
    }

    public bool IsApproved => ApprovedByUserId is not null;

    public bool IsInForce(DateOnly on) =>
        IsActive && EffectiveFrom <= on && (EffectiveTo is not { } to || to >= on);

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>One medicine in a look-alike group, with the spelling that tells it from the others.</summary>
public sealed class LasaGroupMember : AuditableEntity
{
    public Guid LasaGroupId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    /// <summary>
    /// The tall-man spelling, exactly as approved. Null means "no special spelling for this one" --
    /// a group can have one member that needs emphasising and one that does not.
    /// </summary>
    public string? TallManName { get; private set; }

    public int DisplayOrder { get; private set; }

    private LasaGroupMember()
    {
    }

    internal static LasaGroupMember Create(Guid lasaGroupId, Guid medicationConceptId, string? tallManName, int displayOrder)
    {
        var member = new LasaGroupMember
        {
            LasaGroupId = lasaGroupId,
            MedicationConceptId = medicationConceptId,
            DisplayOrder = displayOrder,
        };

        member.SetTallManName(tallManName);

        return member;
    }

    public void SetTallManName(string? tallManName) =>
        TallManName = string.IsNullOrWhiteSpace(tallManName) ? null : tallManName.Trim();

    public void SetDisplayOrder(int displayOrder) => DisplayOrder = displayOrder;
}
