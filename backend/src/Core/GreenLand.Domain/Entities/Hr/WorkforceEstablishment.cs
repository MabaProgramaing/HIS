using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// The approved headcount plan for one (Facility, OrgUnit, Job) combination -- e.g. "ICU is approved
/// for 20 Registered Nurses." Individual <see cref="Position"/> seats are created against this plan;
/// this entity does not track fill state itself (see spec §6 -- filled/vacant counts are a query over
/// Position, not a stored field here).
/// </summary>
public sealed class WorkforceEstablishment : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public Guid OrgUnitId { get; private set; }

    public Guid JobId { get; private set; }

    public int ApprovedHeadcount { get; private set; }

    public decimal? BudgetedSalaryTotal { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    private WorkforceEstablishment()
    {
    }

    public static WorkforceEstablishment Create(
        Guid facilityId,
        Guid orgUnitId,
        Guid jobId,
        int approvedHeadcount,
        DateOnly effectiveFrom,
        decimal? budgetedSalaryTotal = null,
        DateOnly? effectiveTo = null)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (approvedHeadcount < 0)
            throw new ArgumentException("Approved headcount cannot be negative.", nameof(approvedHeadcount));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before effective-from date.", nameof(effectiveTo));

        return new WorkforceEstablishment
        {
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            JobId = jobId,
            ApprovedHeadcount = approvedHeadcount,
            BudgetedSalaryTotal = budgetedSalaryTotal,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = true
        };
    }

    public void Update(int approvedHeadcount, decimal? budgetedSalaryTotal, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (approvedHeadcount < 0)
            throw new ArgumentException("Approved headcount cannot be negative.", nameof(approvedHeadcount));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before effective-from date.", nameof(effectiveTo));

        ApprovedHeadcount = approvedHeadcount;
        BudgetedSalaryTotal = budgetedSalaryTotal;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
