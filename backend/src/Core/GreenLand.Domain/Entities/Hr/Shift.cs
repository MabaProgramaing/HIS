using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A reusable shift template (spec §36) -- start/end time, break, grace period, and the weekend/
/// night-differential rules the <see cref="AttendanceRecord"/> calculation reads directly off it, since no
/// generic rule engine exists yet.</summary>
public sealed class Shift : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public ShiftType Type { get; private set; }

    public TimeOnly StartTime { get; private set; }

    public TimeOnly EndTime { get; private set; }

    public bool CrossesMidnight { get; private set; }

    public int BreakMinutes { get; private set; }

    public int GracePeriodMinutes { get; private set; }

    public decimal MinimumHours { get; private set; }

    public decimal MaximumHours { get; private set; }

    public TimeOnly? NightWindowStart { get; private set; }

    public TimeOnly? NightWindowEnd { get; private set; }

    public DayOfWeek? WeekendDay1 { get; private set; }

    public DayOfWeek? WeekendDay2 { get; private set; }

    public bool IsActive { get; private set; }

    private Shift()
    {
    }

    public static Shift Create(
        Guid facilityId,
        string code,
        string name,
        ShiftType type,
        TimeOnly startTime,
        TimeOnly endTime,
        bool crossesMidnight,
        int breakMinutes,
        int gracePeriodMinutes,
        decimal minimumHours,
        decimal maximumHours,
        TimeOnly? nightWindowStart,
        TimeOnly? nightWindowEnd,
        DayOfWeek? weekendDay1,
        DayOfWeek? weekendDay2)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Shift code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Shift name is required.", nameof(name));

        if (breakMinutes < 0)
            throw new ArgumentException("Break minutes cannot be negative.", nameof(breakMinutes));

        if (gracePeriodMinutes < 0)
            throw new ArgumentException("Grace period cannot be negative.", nameof(gracePeriodMinutes));

        if (minimumHours <= 0)
            throw new ArgumentException("Minimum hours must be greater than zero.", nameof(minimumHours));

        if (maximumHours < minimumHours)
            throw new ArgumentException("Maximum hours cannot be less than minimum hours.", nameof(maximumHours));

        return new Shift
        {
            FacilityId = facilityId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            StartTime = startTime,
            EndTime = endTime,
            CrossesMidnight = crossesMidnight,
            BreakMinutes = breakMinutes,
            GracePeriodMinutes = gracePeriodMinutes,
            MinimumHours = minimumHours,
            MaximumHours = maximumHours,
            NightWindowStart = nightWindowStart,
            NightWindowEnd = nightWindowEnd,
            WeekendDay1 = weekendDay1,
            WeekendDay2 = weekendDay2,
            IsActive = true
        };
    }

    public void Update(
        string name,
        ShiftType type,
        TimeOnly startTime,
        TimeOnly endTime,
        bool crossesMidnight,
        int breakMinutes,
        int gracePeriodMinutes,
        decimal minimumHours,
        decimal maximumHours,
        TimeOnly? nightWindowStart,
        TimeOnly? nightWindowEnd,
        DayOfWeek? weekendDay1,
        DayOfWeek? weekendDay2)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Shift name is required.", nameof(name));

        if (breakMinutes < 0)
            throw new ArgumentException("Break minutes cannot be negative.", nameof(breakMinutes));

        if (gracePeriodMinutes < 0)
            throw new ArgumentException("Grace period cannot be negative.", nameof(gracePeriodMinutes));

        if (minimumHours <= 0)
            throw new ArgumentException("Minimum hours must be greater than zero.", nameof(minimumHours));

        if (maximumHours < minimumHours)
            throw new ArgumentException("Maximum hours cannot be less than minimum hours.", nameof(maximumHours));

        Name = name.Trim();
        Type = type;
        StartTime = startTime;
        EndTime = endTime;
        CrossesMidnight = crossesMidnight;
        BreakMinutes = breakMinutes;
        GracePeriodMinutes = gracePeriodMinutes;
        MinimumHours = minimumHours;
        MaximumHours = maximumHours;
        NightWindowStart = nightWindowStart;
        NightWindowEnd = nightWindowEnd;
        WeekendDay1 = weekendDay1;
        WeekendDay2 = weekendDay2;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
