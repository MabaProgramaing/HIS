using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One date range an employee has flagged as unavailable for scheduling (spec §162), a child row of <see cref="EmployeePreference"/>.</summary>
public sealed class EmployeeUnavailablePeriod : AuditableEntity
{
    public Guid EmployeePreferenceId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public string? Reason { get; private set; }

    private EmployeeUnavailablePeriod()
    {
    }

    public static EmployeeUnavailablePeriod Create(Guid employeePreferenceId, DateOnly startDate, DateOnly endDate, string? reason)
    {
        if (employeePreferenceId == Guid.Empty)
            throw new ArgumentException("Employee preference is required.", nameof(employeePreferenceId));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        return new EmployeeUnavailablePeriod
        {
            EmployeePreferenceId = employeePreferenceId,
            StartDate = startDate,
            EndDate = endDate,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }
}
