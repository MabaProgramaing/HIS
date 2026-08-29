using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An admin-configurable, effective-dated retention period for one record category (spec §52),
/// mirroring <see cref="SchedulingPolicy"/>'s exact shape: fixed fields, facility-or-company-wide scope,
/// Create/Activate/Deactivate only -- a rule change is a brand-new row via a "revise" command, never an
/// in-place edit, so a compliance decision already made is never silently reinterpreted.
///
/// Deliberately carries no hardcoded default retention period for any category, unlike
/// <see cref="SchedulingPolicy"/>/<see cref="WorkCalendar"/>'s resolvers -- there is no honest default
/// number of years to fall back to for a legal retention requirement; a category with no configured
/// policy simply has none, and downstream consumers must treat that as "not yet decided," not "zero."</summary>
public sealed class RecordRetentionPolicy : AuditableEntity
{
    public RecordRetentionCategory Category { get; private set; }

    public Guid? FacilityId { get; private set; }

    public int RetentionYears { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public bool IsActive { get; private set; }

    private RecordRetentionPolicy()
    {
    }

    public static RecordRetentionPolicy Create(RecordRetentionCategory category, Guid? facilityId, DateOnly effectiveFrom, int retentionYears)
    {
        if (retentionYears <= 0)
            throw new ArgumentException("Retention years must be greater than zero.", nameof(retentionYears));

        return new RecordRetentionPolicy
        {
            Category = category,
            FacilityId = facilityId,
            EffectiveFrom = effectiveFrom,
            RetentionYears = retentionYears,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
