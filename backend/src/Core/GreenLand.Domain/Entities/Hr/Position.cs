using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One budgeted seat (e.g. "ICU Registered Nurse #17") -- exists even while vacant. Distinct from
/// <see cref="Job"/> (the role definition) and from <see cref="WorkforceEstablishment"/> (the approved
/// headcount plan a position is created against).
/// </summary>
public sealed class Position : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public Guid JobId { get; private set; }

    public Guid FacilityId { get; private set; }

    public Guid OrgUnitId { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public Guid? JobGradeId { get; private set; }

    public decimal Fte { get; private set; }

    public decimal? BudgetedSalary { get; private set; }

    public PositionEmploymentType EmploymentType { get; private set; }

    public Guid? ReportingPositionId { get; private set; }

    public Guid? FunctionalManagerPositionId { get; private set; }

    public PositionStatus Status { get; private set; }

    public bool IsTemporary { get; private set; }

    public bool IsActingRole { get; private set; }

    public bool IsBudgeted { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Set only while <see cref="Status"/> is <see cref="PositionStatus.Future"/> -- the date
    /// the daily <c>OpenFuturePositionsJob</c> compares against to decide when to call
    /// <see cref="OpenForHiring"/>. Null the rest of the time (a position is never "future" without this,
    /// and never keeps a stale date once it opens).</summary>
    public DateOnly? EffectiveDate { get; private set; }

    private Position()
    {
    }

    public static Position Create(
        string code,
        Guid jobId,
        Guid facilityId,
        Guid orgUnitId,
        PositionEmploymentType employmentType,
        Guid? costCenterId = null,
        Guid? jobGradeId = null,
        decimal fte = 1.0m,
        decimal? budgetedSalary = null,
        Guid? reportingPositionId = null,
        Guid? functionalManagerPositionId = null,
        bool isTemporary = false,
        bool isActingRole = false,
        bool isBudgeted = true)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Position code is required.", nameof(code));

        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (fte is <= 0 or > 1)
            throw new ArgumentException("FTE must be greater than 0 and no more than 1.", nameof(fte));

        return new Position
        {
            Code = code.Trim().ToUpperInvariant(),
            JobId = jobId,
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            CostCenterId = costCenterId,
            JobGradeId = jobGradeId,
            Fte = fte,
            BudgetedSalary = budgetedSalary,
            EmploymentType = employmentType,
            ReportingPositionId = reportingPositionId,
            FunctionalManagerPositionId = functionalManagerPositionId,
            Status = PositionStatus.Vacant,
            IsTemporary = isTemporary,
            IsActingRole = isActingRole,
            IsBudgeted = isBudgeted,
            IsActive = true
        };
    }

    public void Update(
        Guid jobId,
        Guid orgUnitId,
        PositionEmploymentType employmentType,
        Guid? costCenterId,
        Guid? jobGradeId,
        decimal fte,
        decimal? budgetedSalary,
        Guid? reportingPositionId,
        Guid? functionalManagerPositionId,
        bool isTemporary,
        bool isActingRole,
        bool isBudgeted)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (fte is <= 0 or > 1)
            throw new ArgumentException("FTE must be greater than 0 and no more than 1.", nameof(fte));

        if (reportingPositionId == Id)
            throw new ArgumentException("A position cannot report to itself.", nameof(reportingPositionId));

        JobId = jobId;
        OrgUnitId = orgUnitId;
        EmploymentType = employmentType;
        CostCenterId = costCenterId;
        JobGradeId = jobGradeId;
        Fte = fte;
        BudgetedSalary = budgetedSalary;
        ReportingPositionId = reportingPositionId;
        FunctionalManagerPositionId = functionalManagerPositionId;
        IsTemporary = isTemporary;
        IsActingRole = isActingRole;
        IsBudgeted = isBudgeted;
    }

    public void MarkFilled()
    {
        if (Status is PositionStatus.Abolished)
            throw new InvalidOperationException("Cannot fill an abolished position.");

        Status = PositionStatus.Filled;
    }

    public void MarkVacant()
    {
        if (Status is PositionStatus.Abolished)
            throw new InvalidOperationException("Cannot vacate an abolished position.");

        Status = PositionStatus.Vacant;
    }

    public void Freeze()
    {
        if (Status is not PositionStatus.Vacant)
            throw new InvalidOperationException("Only a vacant position can be frozen.");

        Status = PositionStatus.Frozen;
    }

    public void Unfreeze()
    {
        if (Status is not PositionStatus.Frozen)
            throw new InvalidOperationException("Only a frozen position can be unfrozen.");

        Status = PositionStatus.Vacant;
    }

    public void Abolish()
    {
        if (Status is PositionStatus.Filled)
            throw new InvalidOperationException("Cannot abolish a filled position -- vacate it first.");

        Status = PositionStatus.Abolished;
    }

    /// <summary>An explicit HR classification (P1 gap-analysis finding) -- not derived automatically
    /// from any FTE calculation. Callable from <see cref="PositionStatus.Vacant"/> or
    /// <see cref="PositionStatus.Filled"/>; <see cref="MarkFilled"/>/<see cref="MarkVacant"/> already
    /// transition freely out of it again with no change needed.</summary>
    public void MarkPartiallyFilled()
    {
        if (Status is not (PositionStatus.Vacant or PositionStatus.Filled))
            throw new InvalidOperationException("Only a vacant or filled position can be marked partially filled.");

        Status = PositionStatus.PartiallyFilled;
    }

    /// <summary>Budgets this newly-created position for a future effective date instead of opening it
    /// for hiring immediately (P1 gap-analysis finding) -- called right after <see cref="Create"/>, so
    /// the position is guaranteed still <see cref="PositionStatus.Vacant"/>.</summary>
    public void ScheduleForFuture(DateOnly effectiveDate)
    {
        if (Status != PositionStatus.Vacant)
            throw new InvalidOperationException("Only a vacant position can be scheduled for the future.");

        Status = PositionStatus.Future;
        EffectiveDate = effectiveDate;
    }

    /// <summary>The one way out of <see cref="PositionStatus.Future"/> -- called once the scheduled
    /// effective date arrives (see the daily <c>OpenFuturePositionsJob</c>), or manually by HR ahead of
    /// schedule.</summary>
    public void OpenForHiring()
    {
        if (Status != PositionStatus.Future)
            throw new InvalidOperationException("Only a future-dated position can be opened for hiring.");

        Status = PositionStatus.Vacant;
        EffectiveDate = null;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
