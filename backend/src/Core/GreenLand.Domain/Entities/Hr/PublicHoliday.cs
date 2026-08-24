using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One calendar holiday (spec §105) that the Attendance Engine checks when classifying a day's
/// worked minutes. A null <see cref="FacilityId"/> applies the holiday to every facility; a specific one
/// scopes it to that facility only, since different facilities can run different holiday calendars. This
/// is deliberately just the piece the Attendance Engine needs, not the full HR Calendar (spec §104), which
/// aggregates unrelated event types (payroll periods, training, contract expirations) that have no
/// Attendance dependency.</summary>
public sealed class PublicHoliday : AuditableEntity
{
    public Guid? FacilityId { get; private set; }

    public DateOnly HolidayDate { get; private set; }

    public string Name { get; private set; } = null!;

    public HolidayType Type { get; private set; }

    public bool IsActive { get; private set; }

    private PublicHoliday()
    {
    }

    public static PublicHoliday Create(Guid? facilityId, DateOnly holidayDate, string name, HolidayType type)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Holiday name is required.", nameof(name));

        return new PublicHoliday
        {
            FacilityId = facilityId,
            HolidayDate = holidayDate,
            Name = name.Trim(),
            Type = type,
            IsActive = true
        };
    }

    public void Update(DateOnly holidayDate, string name, HolidayType type)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Holiday name is required.", nameof(name));

        HolidayDate = holidayDate;
        Name = name.Trim();
        Type = type;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
