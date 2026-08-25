using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A calibration session (spec §68) -- HR groups a set of <see cref="PerformanceReview"/>s, usually by
/// department/facility, and reviews them together to detect inconsistent manager ratings. Scope is
/// optional (both null = an org-wide session); at least one of <see cref="OrgUnitId"/>/
/// <see cref="FacilityId"/> being set narrows which reviews the calibrator works through, but the actual
/// membership is simply "every <see cref="CalibrationAdjustment"/> recorded against this session" -- no
/// separate roster/membership table.
/// </summary>
public sealed class CalibrationSession : AuditableEntity
{
    public Guid CycleId { get; private set; }

    public string Name { get; private set; } = null!;

    public Guid? OrgUnitId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public Guid CalibratorId { get; private set; }

    public CalibrationSessionStatus Status { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private CalibrationSession()
    {
    }

    public static CalibrationSession Create(
        Guid cycleId, string name, Guid calibratorId, DateTimeOffset openedAt, Guid? orgUnitId = null, Guid? facilityId = null)
    {
        if (cycleId == Guid.Empty)
            throw new ArgumentException("Cycle is required.", nameof(cycleId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Session name is required.", nameof(name));

        if (calibratorId == Guid.Empty)
            throw new ArgumentException("Calibrator is required.", nameof(calibratorId));

        return new CalibrationSession
        {
            CycleId = cycleId,
            Name = name.Trim(),
            OrgUnitId = orgUnitId,
            FacilityId = facilityId,
            CalibratorId = calibratorId,
            Status = CalibrationSessionStatus.Open,
            OpenedAt = openedAt
        };
    }

    public void Close(DateTimeOffset closedAt)
    {
        if (Status != CalibrationSessionStatus.Open)
            throw new InvalidOperationException("Only an open calibration session can be closed.");

        Status = CalibrationSessionStatus.Closed;
        ClosedAt = closedAt;
    }
}
