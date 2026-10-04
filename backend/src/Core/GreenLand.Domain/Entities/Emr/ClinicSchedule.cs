using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One weekly clinic session: a provider sees patients for a department on one weekday between two
/// local times, in fixed-length slots. A provider with Sunday and Tuesday mornings has two rows.
///
/// <para>
/// Times are <b>local clinic time</b> in <see cref="TimeZoneId"/>, because that is how a clinic's hours
/// are stated ("Sunday 08:00-13:00") and they must stay 08:00 across a daylight-saving change.
/// <see cref="SlotsOn"/> turns them into instants for one date.
/// </para>
/// </summary>
public sealed class ClinicSchedule : AuditableEntity
{
    public const int MinSlotMinutes = 5;

    public const int MaxSlotMinutes = 240;

    public const string DefaultTimeZoneId = "Asia/Hebron";

    public Guid ProviderId { get; private set; }

    /// <summary>Coded department ("department" catalog); <see cref="Department"/> keeps the text snapshot.</summary>
    public Guid DepartmentItemId { get; private set; }

    public string Department { get; private set; } = null!;

    public DayOfWeek DayOfWeek { get; private set; }

    public TimeOnly StartTime { get; private set; }

    public TimeOnly EndTime { get; private set; }

    public int SlotMinutes { get; private set; }

    public string TimeZoneId { get; private set; } = DefaultTimeZoneId;

    /// <summary>First date the session runs; null = already running.</summary>
    public DateOnly? EffectiveFrom { get; private set; }

    /// <summary>Last date the session runs; null = open-ended.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    private ClinicSchedule()
    {
    }

    public static ClinicSchedule Create(
        Guid providerId,
        Guid departmentItemId,
        string department,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotMinutes,
        string? timeZoneId = null,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null)
    {
        if (providerId == Guid.Empty)
            throw new ArgumentException("A provider is required.", nameof(providerId));

        if (departmentItemId == Guid.Empty || string.IsNullOrWhiteSpace(department))
            throw new ArgumentException("A department is required.", nameof(departmentItemId));

        var schedule = new ClinicSchedule
        {
            ProviderId = providerId,
            DepartmentItemId = departmentItemId,
            Department = department.Trim(),
            IsActive = true,
        };

        schedule.SetHours(dayOfWeek, startTime, endTime, slotMinutes, timeZoneId, effectiveFrom, effectiveTo);
        return schedule;
    }

    public void Update(
        Guid departmentItemId,
        string department,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotMinutes,
        string? timeZoneId,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo)
    {
        if (departmentItemId == Guid.Empty || string.IsNullOrWhiteSpace(department))
            throw new ArgumentException("A department is required.", nameof(departmentItemId));

        DepartmentItemId = departmentItemId;
        Department = department.Trim();
        SetHours(dayOfWeek, startTime, endTime, slotMinutes, timeZoneId, effectiveFrom, effectiveTo);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Whether this session runs on the given local date.</summary>
    public bool RunsOn(DateOnly date) =>
        IsActive
        && date.DayOfWeek == DayOfWeek
        && (EffectiveFrom is null || date >= EffectiveFrom.Value)
        && (EffectiveTo is null || date <= EffectiveTo.Value);

    /// <summary>Whether two sessions of the same provider would see patients at the same time.</summary>
    public bool OverlapsHours(DayOfWeek dayOfWeek, TimeOnly start, TimeOnly end) =>
        DayOfWeek == dayOfWeek && StartTime < end && start < EndTime;

    /// <summary>
    /// The session's slots on <paramref name="date"/> as instants, start to end in
    /// <see cref="SlotMinutes"/> steps; a final partial slot is dropped. Empty when the session does not
    /// run that day.
    /// </summary>
    public IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> SlotsOn(DateOnly date)
    {
        if (!RunsOn(date))
            return [];

        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        var sessionMinutes = (int)(EndTime - StartTime).TotalMinutes;
        var slots = new List<(DateTimeOffset, DateTimeOffset)>();

        // Counted in whole minutes from the start: TimeOnly arithmetic wraps at midnight.
        for (var offset = 0; offset + SlotMinutes <= sessionMinutes; offset += SlotMinutes)
        {
            var start = StartTime.AddMinutes(offset);
            slots.Add((ToInstant(date, start, zone), ToInstant(date, start.AddMinutes(SlotMinutes), zone)));
        }

        return slots;
    }

    private static DateTimeOffset ToInstant(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private void SetHours(
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotMinutes,
        string? timeZoneId,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo)
    {
        if (!Enum.IsDefined(dayOfWeek))
            throw new ArgumentOutOfRangeException(nameof(dayOfWeek));

        if (endTime <= startTime)
            throw new ArgumentException("The session must end after it starts.", nameof(endTime));

        if (slotMinutes is < MinSlotMinutes or > MaxSlotMinutes)
            throw new ArgumentOutOfRangeException(nameof(slotMinutes), $"A slot is {MinSlotMinutes}-{MaxSlotMinutes} minutes.");

        if ((endTime - startTime).TotalMinutes < slotMinutes)
            throw new ArgumentException("The session is shorter than one slot.", nameof(slotMinutes));

        if (effectiveFrom is { } from && effectiveTo is { } to && to < from)
            throw new ArgumentException("The session cannot end before it begins.", nameof(effectiveTo));

        var zone = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId.Trim();
        _ = TimeZoneInfo.FindSystemTimeZoneById(zone); // throws for an id the host cannot resolve

        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
        SlotMinutes = slotMinutes;
        TimeZoneId = zone;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }
}
