namespace GreenLand.Application.Features.Hr.Facilities;

/// <summary>
/// A facility's time zone is the clock every attendance window is computed against
/// (<c>AttendanceRecalculationRunner</c> resolves it to find each day's local midnight). An id the host
/// cannot resolve falls back to UTC there, silently -- shifts, lateness and overtime then land hours out
/// for a whole facility, with nothing to show for it but wrong numbers. The value was only ever checked
/// for length, so any string up to 100 characters was accepted and the failure surfaced months later in
/// the attendance figures rather than in the screen that set it.
/// </summary>
public static class FacilityTimeZone
{
    /// <summary>
    /// Whether the host can resolve this id. Blank is allowed and means "not configured" -- the runner
    /// treats that as UTC deliberately, which is a decision rather than a typo.
    /// </summary>
    public static bool IsResolvable(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return true;

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    public const string Message =
        "'{PropertyValue}' is not a time zone this server recognises. Use an IANA id such as 'Asia/Hebron'.";
}
