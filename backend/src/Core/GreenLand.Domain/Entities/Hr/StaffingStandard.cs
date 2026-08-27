using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One workload-based staffing rule (spec §87) -- e.g. "1 Registered Nurse per 4 patients" for the ICU
/// org unit, expressed as <see cref="WorkloadUnitsPerStaff"/> = 4 against <see cref="MetricType"/> =
/// PatientVolume. Required headcount for a real period is never stored here -- it is always computed live
/// by dividing a <see cref="WorkloadAssessment"/>'s matching metric value by this rate (see
/// <c>GetRequiredStaffingForAssessmentQueryHandler</c>), the same "plan vs. live computation" split
/// <see cref="WorkforceEstablishment"/> already draws against <see cref="Position"/> fill state.
/// </summary>
public sealed class StaffingStandard : AuditableEntity
{
    public Guid OrgUnitId { get; private set; }

    public Guid JobId { get; private set; }

    public WorkloadMetricType MetricType { get; private set; }

    public decimal WorkloadUnitsPerStaff { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    private StaffingStandard()
    {
    }

    public static StaffingStandard Create(
        Guid orgUnitId, Guid jobId, WorkloadMetricType metricType, decimal workloadUnitsPerStaff,
        DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (workloadUnitsPerStaff <= 0)
            throw new ArgumentException("Workload units per staff must be greater than zero.", nameof(workloadUnitsPerStaff));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before effective-from date.", nameof(effectiveTo));

        return new StaffingStandard
        {
            OrgUnitId = orgUnitId,
            JobId = jobId,
            MetricType = metricType,
            WorkloadUnitsPerStaff = workloadUnitsPerStaff,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = true
        };
    }

    public void Update(WorkloadMetricType metricType, decimal workloadUnitsPerStaff, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (workloadUnitsPerStaff <= 0)
            throw new ArgumentException("Workload units per staff must be greater than zero.", nameof(workloadUnitsPerStaff));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before effective-from date.", nameof(effectiveTo));

        MetricType = metricType;
        WorkloadUnitsPerStaff = workloadUnitsPerStaff;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
