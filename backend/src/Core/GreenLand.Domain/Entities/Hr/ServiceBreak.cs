using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One gap in an employee's continuous service (spec §187). The four <c>CountsAgainst*</c> flags record
/// whether the gap should interrupt each downstream calculation ("true" = the gap days are excluded from
/// that calculation's continuous-service count, per the spec's "use them correctly ... according to
/// configured policies") -- e.g. a rehire gap typically interrupts all four, while an approved unpaid
/// leave-of-absence might interrupt Benefits/End-of-Service but not Seniority, per whatever policy HR is
/// recording. This build does not retrofit every downstream calculator (leave accrual, seniority-based
/// pay, pension) to actually read these flags -- that is a deliberately deferred, honestly-scoped gap (see
/// the Phase 14 roadmap note); today they are consumed only by this same phase's own Final Settlement
/// tenure calculation (<c>FinalSettlementCalculator</c>), which is the one real, in-scope consumer.
/// <see cref="RehireEmployeeCommand"/> auto-creates one row for the gap between a termination's
/// <see cref="OffboardingCase.LastWorkingDate"/> and the new stint's <see cref="Employee.HireDate"/> --
/// exactly the real, always-true service break spec §186/§187 describes together. HR can also record other
/// breaks (e.g. unpaid leave of absence) directly.
/// </summary>
public sealed class ServiceBreak : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateOnly BreakStart { get; private set; }

    public DateOnly? BreakEnd { get; private set; }

    public string Reason { get; private set; } = null!;

    public bool CountsAgainstSeniority { get; private set; }

    public bool CountsAgainstLeave { get; private set; }

    public bool CountsAgainstBenefits { get; private set; }

    public bool CountsAgainstEndOfService { get; private set; }

    public string? Notes { get; private set; }

    private ServiceBreak()
    {
    }

    public static ServiceBreak Create(
        Guid employeeId,
        DateOnly breakStart,
        DateOnly? breakEnd,
        string reason,
        bool countsAgainstSeniority,
        bool countsAgainstLeave,
        bool countsAgainstBenefits,
        bool countsAgainstEndOfService,
        string? notes = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        if (breakEnd is not null && breakEnd < breakStart)
            throw new ArgumentException("Break end date cannot be before the break start date.", nameof(breakEnd));

        return new ServiceBreak
        {
            EmployeeId = employeeId,
            BreakStart = breakStart,
            BreakEnd = breakEnd,
            Reason = reason.Trim(),
            CountsAgainstSeniority = countsAgainstSeniority,
            CountsAgainstLeave = countsAgainstLeave,
            CountsAgainstBenefits = countsAgainstBenefits,
            CountsAgainstEndOfService = countsAgainstEndOfService,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void Close(DateOnly breakEnd)
    {
        if (BreakEnd is not null)
            throw new InvalidOperationException("This service break already has an end date.");

        if (breakEnd < BreakStart)
            throw new ArgumentException("Break end date cannot be before the break start date.", nameof(breakEnd));

        BreakEnd = breakEnd;
    }
}
