using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Appointments;

/// <summary>
/// Clinic-local dates. Appointments are stored as UTC instants; which day an appointment is on -- for
/// the day board and the arrival queue -- is the clinic's calendar day, not UTC's.
/// </summary>
public static class ClinicClock
{
    public static DateOnly LocalDate(DateTimeOffset instant, string? timeZoneId = null)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(
            string.IsNullOrWhiteSpace(timeZoneId) ? ClinicSchedule.DefaultTimeZoneId : timeZoneId);

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }
}
