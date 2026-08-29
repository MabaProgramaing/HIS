using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec principle "Effective dating: organization ... must preserve historical and future-dated
/// states" (P1 gap-analysis finding: no org-structure-level effective dating existed at all -- only
/// employee-assignment level, via <see cref="EmploymentAssignment"/>). One immutable row per parent
/// assignment an <see cref="OrgUnit"/> has ever had, mirroring <c>ExchangeRate</c>'s own "never edited, a
/// correction is a new row" pattern rather than <see cref="EmploymentAssignment"/>'s open/close-period
/// shape -- a unit's parent is a point-in-time fact resolved by "the latest row whose
/// <see cref="EffectiveFrom"/> has arrived," not an open-ended period needing an explicit close. This is
/// what actually answers "who was this unit's parent as of date X," including for a date in the future a
/// move was scheduled for but hasn't taken effect on <see cref="OrgUnit.ParentId"/> yet -- see
/// <c>MoveOrgUnitCommandHandler</c> and the daily <c>ApplyScheduledOrgUnitMovesJob</c> that applies a
/// future-dated row once its date arrives.</summary>
public sealed class OrgUnitParentHistory : AuditableEntity
{
    public Guid OrgUnitId { get; private set; }

    public Guid? ParentId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    private OrgUnitParentHistory()
    {
    }

    public static OrgUnitParentHistory Create(Guid orgUnitId, Guid? parentId, DateOnly effectiveFrom)
    {
        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        return new OrgUnitParentHistory
        {
            OrgUnitId = orgUnitId,
            ParentId = parentId,
            EffectiveFrom = effectiveFrom
        };
    }
}
