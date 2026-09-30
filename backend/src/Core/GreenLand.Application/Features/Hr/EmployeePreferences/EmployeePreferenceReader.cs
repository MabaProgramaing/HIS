using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.EmployeePreferences.DTOs;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.EmployeePreferences;

/// <summary>
/// Shared assembly logic for <see cref="EmployeePreferenceDto"/> -- reused by both the ESS "get my
/// preferences" query (a single employee) and the admin-facing "preferences for a department" query
/// (many employees at once), so the join/shape logic lives in exactly one place.
/// </summary>
internal static class EmployeePreferenceReader
{
    public static async Task<List<EmployeePreferenceDto>> GetForEmployeesAsync(
        IApplicationDbContext dbContext, IReadOnlyList<Guid> employeeIds, CancellationToken cancellationToken)
    {
        var employees = await dbContext.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => new { e.Id, FirstName = e.Name.FirstName, LastName = e.Name.LastName })
            .ToListAsync(cancellationToken);

        var preferences = await dbContext.EmployeePreferences.AsNoTracking()
            .Where(p => employeeIds.Contains(p.EmployeeId))
            .ToListAsync(cancellationToken);

        var preferenceIds = preferences.Select(p => p.Id).ToList();

        var shifts = await dbContext.EmployeePreferredShifts.AsNoTracking()
            .Where(s => preferenceIds.Contains(s.EmployeePreferenceId)).ToListAsync(cancellationToken);

        var periods = await dbContext.EmployeeUnavailablePeriods.AsNoTracking()
            .Where(u => preferenceIds.Contains(u.EmployeePreferenceId)).ToListAsync(cancellationToken);

        var daysOff = await dbContext.EmployeePreferredDaysOff.AsNoTracking()
            .Where(d => preferenceIds.Contains(d.EmployeePreferenceId)).ToListAsync(cancellationToken);

        var orgUnitIds = preferences.Where(p => p.PreferredOrgUnitId is not null).Select(p => p.PreferredOrgUnitId!.Value).Distinct().ToList();

        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking()
            .Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var result = new List<EmployeePreferenceDto>();

        foreach (var employeeId in employeeIds)
        {
            var employee = employees.FirstOrDefault(e => e.Id == employeeId);

            if (employee is null)
                continue;

            var employeeName = $"{employee.FirstName} {employee.LastName}";
            var preference = preferences.FirstOrDefault(p => p.EmployeeId == employeeId);

            if (preference is null)
            {
                // An employee with no row at all has never submitted, which is a different answer
                // from "submitted nothing" and the one a planner chasing people needs.
                result.Add(new EmployeePreferenceDto(employeeId, employeeName, null, null, [], [], [], null, null));
                continue;
            }

            var preferredShiftIds = shifts.Where(s => s.EmployeePreferenceId == preference.Id).Select(s => s.ShiftId).ToList();

            var unavailablePeriods = periods.Where(u => u.EmployeePreferenceId == preference.Id)
                .Select(u => new UnavailabilityPeriodDto(u.StartDate, u.EndDate, u.Reason)).ToList();

            var preferredDaysOff = daysOff.Where(d => d.EmployeePreferenceId == preference.Id).Select(d => d.DayOfWeek).ToList();
            var orgUnitName = preference.PreferredOrgUnitId is { } id && orgUnitNames.TryGetValue(id, out var name) ? name : null;

            result.Add(new EmployeePreferenceDto(
                employeeId, employeeName, preference.PreferredOrgUnitId, orgUnitName,
                preferredShiftIds, unavailablePeriods, preferredDaysOff, preference.UpdatedAt,
                preference.SubmittedAt));
        }

        return result;
    }
}
