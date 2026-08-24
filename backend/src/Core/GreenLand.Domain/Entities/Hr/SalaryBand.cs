using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A pay band (spec §59) hung directly off the existing <see cref="JobGrade"/> rather than a parallel
/// "Salary Grade" concept -- <see cref="JobGrade.Level"/> already establishes seniority ordering, this
/// entity just attaches the Min/Mid/Max range that ordering is compensated against.
/// <see cref="FacilityId"/> is nullable so one band can apply organization-wide, or a facility can define
/// its own band for the same grade when local pay scales differ (e.g. a different cost-of-living market),
/// matching the "all null = applies everywhere, more specific wins" scoping convention used by
/// <see cref="LeavePolicy"/>/<see cref="PayrollComponent"/>. Compa-Ratio (current salary / midpoint) is
/// deliberately not a stored column here -- it depends on a specific employee's current salary, so it is
/// computed in a query/DTO, never persisted.
/// </summary>
public sealed class SalaryBand : AuditableEntity
{
    public Guid JobGradeId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public decimal MinSalary { get; private set; }

    public decimal MidSalary { get; private set; }

    public decimal MaxSalary { get; private set; }

    public bool IsActive { get; private set; }

    private SalaryBand()
    {
    }

    public static SalaryBand Create(Guid jobGradeId, Guid? facilityId, decimal minSalary, decimal midSalary, decimal maxSalary)
    {
        if (jobGradeId == Guid.Empty)
            throw new ArgumentException("Job grade is required.", nameof(jobGradeId));

        ValidateRange(minSalary, midSalary, maxSalary);

        return new SalaryBand
        {
            JobGradeId = jobGradeId,
            FacilityId = facilityId,
            MinSalary = minSalary,
            MidSalary = midSalary,
            MaxSalary = maxSalary,
            IsActive = true
        };
    }

    public void UpdateRange(decimal minSalary, decimal midSalary, decimal maxSalary)
    {
        ValidateRange(minSalary, midSalary, maxSalary);

        MinSalary = minSalary;
        MidSalary = midSalary;
        MaxSalary = maxSalary;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static void ValidateRange(decimal minSalary, decimal midSalary, decimal maxSalary)
    {
        if (minSalary < 0)
            throw new ArgumentException("Minimum salary cannot be negative.", nameof(minSalary));

        if (midSalary < minSalary || midSalary > maxSalary)
            throw new ArgumentException("Midpoint salary must be between the minimum and maximum.", nameof(midSalary));

        if (maxSalary < minSalary)
            throw new ArgumentException("Maximum salary cannot be below the minimum.", nameof(maxSalary));
    }
}
