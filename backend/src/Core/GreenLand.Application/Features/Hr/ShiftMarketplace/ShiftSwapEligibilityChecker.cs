using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetEmployeeCredentialCompliance;
using GreenLand.Application.Features.Hr.Rostering;
using GreenLand.Application.Features.Hr.SchedulingPolicies;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace;

/// <summary>
/// The qualification/rest validation <see cref="Domain.Entities.Hr.ShiftSwapRequest"/>'s own class doc
/// comment already promises happens "in the Application layer against the actual Shift/Credential/
/// Competency/Attendance data before this ever reaches Approved" -- the P0 gap-analysis finding
/// (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md) confirmed it never actually did.
/// Reuses the same building blocks <see cref="RosterConflictDetector"/> already uses for ordinary roster
/// publishing rather than a second, independent implementation: <see cref="GetEmployeeCredentialComplianceQueryHandler"/>
/// for the mandatory-credential check, <see cref="RosterConflictDetector"/>'s own shift-boundary math, and
/// <see cref="SchedulingPolicyResolver"/> (P2 gap-analysis finding: the minimum-rest rule is now a real
/// per-facility policy, not a hardcoded constant) for the rest-period check.
/// </summary>
public static class ShiftSwapEligibilityChecker
{
    public static async Task<Result> CheckAsync(
        IApplicationDbContext dbContext,
        IBusinessRuleEvaluationService businessRuleEvaluationService,
        IDateTimeProvider dateTimeProvider,
        Guid givingUpEmployeeId,
        Guid receivingEmployeeId,
        Guid shiftId,
        DateOnly entryDate,
        CancellationToken cancellationToken)
    {
        // Job match: whoever ends up doing the work must hold the same job as whoever it was scheduled for
        // -- a swap/offer/pickup changes who does the shift, never what job it's staffed under. Also carries
        // each employee's facility along for the rest-period policy lookup below.
        var jobsByEmployee = await (
            from e in dbContext.Employees.AsNoTracking()
            where e.Id == givingUpEmployeeId || e.Id == receivingEmployeeId
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { e.Id, p.JobId, p.FacilityId })
            .ToDictionaryAsync(x => x.Id, x => x, cancellationToken);

        if (jobsByEmployee.TryGetValue(givingUpEmployeeId, out var givingUp)
            && jobsByEmployee.TryGetValue(receivingEmployeeId, out var receiving)
            && givingUp.JobId != receiving.JobId)
        {
            return Result.Failure(Error.Conflict(
                "ShiftSwapRequest.JobMismatch", "The receiving employee does not hold the same job as the shift being given up."));
        }

        // Credential compliance: the receiving employee must not be missing, or holding an expired/invalid,
        // credential their own job mandates (spec §12.3/§39-40) -- the same check ordinary roster publishing
        // enforces as a Blocking conflict.
        var complianceHandler = new GetEmployeeCredentialComplianceQueryHandler(dbContext, businessRuleEvaluationService, dateTimeProvider);
        var complianceResult = await complianceHandler.Handle(
            new GetEmployeeCredentialComplianceQuery(receivingEmployeeId), cancellationToken);

        if (complianceResult.IsSuccess)
        {
            var gap = complianceResult.Value.RequiredCredentials.FirstOrDefault(i => !i.IsCompliant);

            if (gap is not null)
            {
                return Result.Failure(Error.Conflict(
                    "ShiftSwapRequest.TargetNotCredentialCompliant",
                    $"The receiving employee is missing a valid, current '{gap.CredentialCategory}' credential ({gap.GapReason}) required for their job."));
            }
        }

        // Rest period: the receiving employee's other roster entries immediately around this date must
        // still respect the same minimum-rest rule ordinary roster publishing enforces.
        var shift = await dbContext.Shifts.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shiftId, cancellationToken);

        if (shift is null)
            return Result.Success();

        var nearbyEntries = await dbContext.RosterEntries.AsNoTracking()
            .Where(e => e.EmployeeId == receivingEmployeeId && e.EntryDate != entryDate
                && e.EntryDate >= entryDate.AddDays(-1) && e.EntryDate <= entryDate.AddDays(1))
            .ToListAsync(cancellationToken);

        if (nearbyEntries.Count == 0)
            return Result.Success();

        var otherShiftIds = nearbyEntries.Select(e => e.ShiftId).Distinct().ToList();
        var otherShiftsById = await dbContext.Shifts.AsNoTracking()
            .Where(s => otherShiftIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var candidateStart = RosterConflictDetector.ComputeShiftStart(entryDate, shift);
        var candidateEnd = RosterConflictDetector.ComputeShiftEnd(entryDate, shift);

        var receivingFacilityId = jobsByEmployee.TryGetValue(receivingEmployeeId, out var receivingInfo) ? (Guid?)receivingInfo.FacilityId : null;
        var (minimumRestHoursForFacility, _) = await SchedulingPolicyResolver.ResolveAsync(dbContext, receivingFacilityId, entryDate, cancellationToken);
        var minimumRestBetweenShifts = TimeSpan.FromHours((double)minimumRestHoursForFacility);

        foreach (var nearbyEntry in nearbyEntries)
        {
            if (!otherShiftsById.TryGetValue(nearbyEntry.ShiftId, out var otherShift))
                continue;

            var otherStart = RosterConflictDetector.ComputeShiftStart(nearbyEntry.EntryDate, otherShift);
            var otherEnd = RosterConflictDetector.ComputeShiftEnd(nearbyEntry.EntryDate, otherShift);

            var rest = otherStart >= candidateEnd ? otherStart - candidateEnd : candidateStart - otherEnd;

            if (rest >= TimeSpan.Zero && rest < minimumRestBetweenShifts)
            {
                return Result.Failure(Error.Conflict(
                    "ShiftSwapRequest.InsufficientRest",
                    $"The receiving employee would have only {rest.TotalHours:0.#} hours of rest around this shift " +
                    $"(minimum {minimumRestBetweenShifts.TotalHours:0})."));
            }
        }

        return Result.Success();
    }
}
