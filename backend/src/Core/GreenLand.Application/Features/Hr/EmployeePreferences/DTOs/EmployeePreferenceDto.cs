namespace GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;

public sealed record UnavailabilityPeriodDto(DateOnly StartDate, DateOnly EndDate, string? Reason);

/// <summary>One employee's full submitted preference set (spec §162) -- Preferred Shifts, Unavailable Dates, Preferred Days Off, and a preferred department. Never guaranteed to be honored; a human roster planner consults this data directly, so no field here drives any automatic scheduling logic.</summary>
public sealed record EmployeePreferenceDto(
    Guid EmployeeId,
    string EmployeeName,
    Guid? PreferredOrgUnitId,
    string? PreferredOrgUnitName,
    List<Guid> PreferredShiftIds,
    List<UnavailabilityPeriodDto> UnavailablePeriods,
    List<DayOfWeek> PreferredDaysOff,
    DateTimeOffset? UpdatedAt,
    /// <summary>When the employee last sent this set in, or null if they never have. Distinct from
    /// <paramref name="UpdatedAt"/>, which is an audit stamp and stays null across resubmissions.</summary>
    DateTimeOffset? SubmittedAt);
