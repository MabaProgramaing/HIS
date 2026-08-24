using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Leave Policy Engine (spec §47) -- every field the spec lists, as fixed columns rather than
/// a generic rule engine, matching the precedent already set by <see cref="Shift"/>'s and
/// <see cref="RosterRequirement"/>'s own fields. Scope fields follow <see cref="OnboardingTemplate"/>'s
/// exact "all null = applies to everyone, most-specific-match wins" convention: callers matching a policy
/// to an employee for a given <see cref="LeaveType"/> pick the one whose non-null scope fields all agree
/// with that employee, preferring the policy with the most non-null fields when more than one matches.
/// Policy edits are prospective only -- they never rewrite an already-posted <see cref="LeaveLedgerEntry"/>
/// or a <see cref="LeaveRequest"/>'s own snapshotted <see cref="LeaveRequest.RequiresHrApproval"/>, the same
/// discipline already applied to <see cref="RawAttendanceTransaction"/>/<see cref="RosterEntryChangeLog"/>.</summary>
public sealed class LeavePolicy : AuditableEntity
{
    public Guid LeaveTypeId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public EmployeeType? EmployeeType { get; private set; }

    public Gender? Gender { get; private set; }

    /// <summary>Seniority Rules: only applies to employees whose <see cref="Position.JobGradeId"/> resolves to at least this <see cref="JobGrade.Level"/>.</summary>
    public int? MinJobGradeLevel { get; private set; }

    public decimal AnnualEntitlementDays { get; private set; }

    public AccrualFrequency AccrualFrequency { get; private set; }

    /// <summary>Days credited per accrual run when <see cref="AccrualFrequency"/> is <see cref="Entities.Hr.AccrualFrequency.Monthly"/>; ignored for Annual/Upfront, which post the whole <see cref="AnnualEntitlementDays"/> at once.</summary>
    public decimal AccrualAmountPerPeriod { get; private set; }

    /// <summary>Probation Rules: an open <see cref="ProbationRecord"/> blocks eligibility when true.</summary>
    public bool RequiresProbationComplete { get; private set; }

    public int? MinServiceMonths { get; private set; }

    public decimal? MinRequestDays { get; private set; }

    public decimal? MaxRequestDays { get; private set; }

    public bool CarryForwardAllowed { get; private set; }

    public decimal? CarryForwardMaxDays { get; private set; }

    public int? ExpiryMonthsAfterYearEnd { get; private set; }

    public decimal? RequiresAttachmentAboveDays { get; private set; }

    /// <summary>False = the request only ever needs Manager Review; true = it also needs HR Review, mirroring <see cref="AttendanceAdjustmentStage"/>'s fixed 2-stage shape.</summary>
    public bool RequiresHrApproval { get; private set; }

    public bool AllowEncashment { get; private set; }

    public decimal? MaxEncashmentDaysPerYear { get; private set; }

    public bool AllowNegativeBalance { get; private set; }

    public decimal? MaxNegativeBalanceDays { get; private set; }

    public bool IsActive { get; private set; }

    private LeavePolicy()
    {
    }

    public static LeavePolicy Create(
        Guid leaveTypeId,
        Guid? facilityId,
        EmployeeType? employeeType,
        Gender? gender,
        int? minJobGradeLevel,
        decimal annualEntitlementDays,
        AccrualFrequency accrualFrequency,
        decimal accrualAmountPerPeriod,
        bool requiresProbationComplete,
        int? minServiceMonths,
        decimal? minRequestDays,
        decimal? maxRequestDays,
        bool carryForwardAllowed,
        decimal? carryForwardMaxDays,
        int? expiryMonthsAfterYearEnd,
        decimal? requiresAttachmentAboveDays,
        bool requiresHrApproval,
        bool allowEncashment,
        decimal? maxEncashmentDaysPerYear,
        bool allowNegativeBalance,
        decimal? maxNegativeBalanceDays)
    {
        if (leaveTypeId == Guid.Empty)
            throw new ArgumentException("Leave type is required.", nameof(leaveTypeId));

        if (annualEntitlementDays < 0)
            throw new ArgumentException("Annual entitlement cannot be negative.", nameof(annualEntitlementDays));

        if (minRequestDays is not null && maxRequestDays is not null && minRequestDays > maxRequestDays)
            throw new ArgumentException("Minimum request days cannot exceed maximum request days.", nameof(minRequestDays));

        return new LeavePolicy
        {
            LeaveTypeId = leaveTypeId,
            FacilityId = facilityId,
            EmployeeType = employeeType,
            Gender = gender,
            MinJobGradeLevel = minJobGradeLevel,
            AnnualEntitlementDays = annualEntitlementDays,
            AccrualFrequency = accrualFrequency,
            AccrualAmountPerPeriod = accrualAmountPerPeriod,
            RequiresProbationComplete = requiresProbationComplete,
            MinServiceMonths = minServiceMonths,
            MinRequestDays = minRequestDays,
            MaxRequestDays = maxRequestDays,
            CarryForwardAllowed = carryForwardAllowed,
            CarryForwardMaxDays = carryForwardMaxDays,
            ExpiryMonthsAfterYearEnd = expiryMonthsAfterYearEnd,
            RequiresAttachmentAboveDays = requiresAttachmentAboveDays,
            RequiresHrApproval = requiresHrApproval,
            AllowEncashment = allowEncashment,
            MaxEncashmentDaysPerYear = maxEncashmentDaysPerYear,
            AllowNegativeBalance = allowNegativeBalance,
            MaxNegativeBalanceDays = maxNegativeBalanceDays,
            IsActive = true
        };
    }

    public void Update(
        Guid? facilityId,
        EmployeeType? employeeType,
        Gender? gender,
        int? minJobGradeLevel,
        decimal annualEntitlementDays,
        AccrualFrequency accrualFrequency,
        decimal accrualAmountPerPeriod,
        bool requiresProbationComplete,
        int? minServiceMonths,
        decimal? minRequestDays,
        decimal? maxRequestDays,
        bool carryForwardAllowed,
        decimal? carryForwardMaxDays,
        int? expiryMonthsAfterYearEnd,
        decimal? requiresAttachmentAboveDays,
        bool requiresHrApproval,
        bool allowEncashment,
        decimal? maxEncashmentDaysPerYear,
        bool allowNegativeBalance,
        decimal? maxNegativeBalanceDays)
    {
        if (annualEntitlementDays < 0)
            throw new ArgumentException("Annual entitlement cannot be negative.", nameof(annualEntitlementDays));

        if (minRequestDays is not null && maxRequestDays is not null && minRequestDays > maxRequestDays)
            throw new ArgumentException("Minimum request days cannot exceed maximum request days.", nameof(minRequestDays));

        FacilityId = facilityId;
        EmployeeType = employeeType;
        Gender = gender;
        MinJobGradeLevel = minJobGradeLevel;
        AnnualEntitlementDays = annualEntitlementDays;
        AccrualFrequency = accrualFrequency;
        AccrualAmountPerPeriod = accrualAmountPerPeriod;
        RequiresProbationComplete = requiresProbationComplete;
        MinServiceMonths = minServiceMonths;
        MinRequestDays = minRequestDays;
        MaxRequestDays = maxRequestDays;
        CarryForwardAllowed = carryForwardAllowed;
        CarryForwardMaxDays = carryForwardMaxDays;
        ExpiryMonthsAfterYearEnd = expiryMonthsAfterYearEnd;
        RequiresAttachmentAboveDays = requiresAttachmentAboveDays;
        RequiresHrApproval = requiresHrApproval;
        AllowEncashment = allowEncashment;
        MaxEncashmentDaysPerYear = maxEncashmentDaysPerYear;
        AllowNegativeBalance = allowNegativeBalance;
        MaxNegativeBalanceDays = maxNegativeBalanceDays;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
