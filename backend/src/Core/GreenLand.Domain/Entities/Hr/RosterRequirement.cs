using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A staffing template line (spec §38) -- "this org unit needs at least N employees in this job,
/// at this job grade or above, on this shift, on this day of the week." <see cref="DayOfWeek"/> null means
/// the requirement applies every day. The Roster Rule Engine (<see cref="RosterConflict"/> generation)
/// evaluates a published period's <see cref="RosterEntry"/> rows against these to flag understaffing --
/// patient-volume/bed-occupancy/acuity-driven requirement counts (spec's other listed dimensions) are a
/// natural future refinement once those signals exist elsewhere in the system, not modeled here.</summary>
public sealed class RosterRequirement : AuditableEntity
{
    public Guid OrgUnitId { get; private set; }

    public Guid ShiftId { get; private set; }

    public Guid JobId { get; private set; }

    public DayOfWeek? DayOfWeek { get; private set; }

    public int MinimumCount { get; private set; }

    public int? MinimumJobGradeLevel { get; private set; }

    public bool IsActive { get; private set; }

    private RosterRequirement()
    {
    }

    public static RosterRequirement Create(
        Guid orgUnitId, Guid shiftId, Guid jobId, DayOfWeek? dayOfWeek, int minimumCount, int? minimumJobGradeLevel)
    {
        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (shiftId == Guid.Empty)
            throw new ArgumentException("Shift is required.", nameof(shiftId));

        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (minimumCount <= 0)
            throw new ArgumentException("Minimum count must be at least 1.", nameof(minimumCount));

        return new RosterRequirement
        {
            OrgUnitId = orgUnitId,
            ShiftId = shiftId,
            JobId = jobId,
            DayOfWeek = dayOfWeek,
            MinimumCount = minimumCount,
            MinimumJobGradeLevel = minimumJobGradeLevel,
            IsActive = true
        };
    }

    public void Update(int minimumCount, int? minimumJobGradeLevel)
    {
        if (minimumCount <= 0)
            throw new ArgumentException("Minimum count must be at least 1.", nameof(minimumCount));

        MinimumCount = minimumCount;
        MinimumJobGradeLevel = minimumJobGradeLevel;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
