using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetEmployeeCredentialCompliance;
using GreenLand.Application.Features.Hr.SchedulingPolicies;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering;

/// <summary>
/// The Roster Rule Engine (spec §39-40): a fixed set of checks -- no general configurable rule engine
/// exists yet, matching every other "rule" this codebase has (Shift's weekend/night-differential fields,
/// Credential Expiry), except the rest/consecutive-days thresholds themselves, which are now a real
/// per-facility <see cref="SchedulingPolicy"/> (P2 gap-analysis finding) resolved via
/// <see cref="SchedulingPolicyResolver"/> instead of a hardcoded constant. Implements the subset of spec
/// §39-40's rules this build has real data for: Understaffing (against <see cref="RosterRequirement"/>),
/// Double Booking, Rest Violation, Max Consecutive Days, Expired Competency, and Invalid Credential --
/// <see cref="RosterConflictSeverity.Blocking"/> when the employee's own job actually requires that
/// credential category (spec §12.3: "warning or hard block when a schedule violates coverage, credential,
/// rest or contract rules"; cross-referenced against the same <c>"Credentialing.RequiredForJob"</c> Business
/// Rule Engine category <see cref="GetEmployeeCredentialComplianceQueryHandler"/> already evaluates),
/// <see cref="RosterConflictSeverity.Information"/> for any other current credential that happens to be
/// invalid but isn't actually mandatory for this employee's role. Overstaffing is not modeled (no
/// maximum-headcount field exists on <see cref="RosterRequirement"/> since the spec never defines one);
/// Missing Required Skill is folded into Understaffing rather than duplicated; Excessive Overtime and
/// leave/training conflicts are skipped -- a roster period is normally a future schedule with no real
/// Attendance/Leave/Training data yet to check against.
/// </summary>
public static class RosterConflictDetector
{
    public static async Task<Result<int>> DetectAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService,
        IDateTimeProvider dateTimeProvider, Guid rosterPeriodId, CancellationToken cancellationToken)
    {
        var period = await unitOfWork.Repository<RosterPeriod>().GetByIdAsync(rosterPeriodId, cancellationToken);

        if (period is null)
            return Result.Failure<int>(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{rosterPeriodId}' was not found."));

        var conflictRepository = unitOfWork.Repository<RosterConflict>();

        var existingUnresolved = await dbContext.RosterConflicts.AsNoTracking()
            .Where(c => c.RosterPeriodId == rosterPeriodId && c.ResolvedAt == null)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in existingUnresolved)
            await conflictRepository.SoftDeleteAsync(id, cancellationToken);

        var entries = await dbContext.RosterEntries.AsNoTracking().Where(e => e.RosterPeriodId == rosterPeriodId).ToListAsync(cancellationToken);
        var requirements = await dbContext.RosterRequirements.AsNoTracking()
            .Where(r => r.OrgUnitId == period.OrgUnitId && r.IsActive)
            .ToListAsync(cancellationToken);

        var shiftIds = entries.Select(e => e.ShiftId).Concat(requirements.Select(r => r.ShiftId)).Distinct().ToList();
        var shiftsById = await dbContext.Shifts.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);

        var filledEntries = entries.Where(e => e.EmployeeId is not null).ToList();
        var employeeIds = filledEntries.Select(e => e.EmployeeId!.Value).Distinct().ToList();

        var employeeJobInfo = await (
            from emp in dbContext.Employees.AsNoTracking()
            where employeeIds.Contains(emp.Id)
            join pos in dbContext.Positions.AsNoTracking() on emp.CurrentPositionId equals pos.Id
            select new EmployeeJobInfo(emp.Id, pos.JobId, pos.JobGradeId))
            .ToListAsync(cancellationToken);

        var jobGradeLevels = await dbContext.JobGrades.AsNoTracking().ToDictionaryAsync(g => g.Id, g => g.Level, cancellationToken);

        // Spec §12/P2 gap-analysis finding: the rest/consecutive-days thresholds are now a real per-facility
        // policy, resolved as of the period's own start date, not the fixed 11h/6-day constants this used to be.
        var facilityId = await dbContext.OrgUnits.AsNoTracking()
            .Where(u => u.Id == period.OrgUnitId).Select(u => (Guid?)u.FacilityId).FirstOrDefaultAsync(cancellationToken);
        var (minimumRestHours, maxConsecutiveDays) = await SchedulingPolicyResolver.ResolveAsync(dbContext, facilityId, period.PeriodStart, cancellationToken);

        var conflicts = new List<RosterConflict>();

        DetectUnderstaffing(period, requirements, filledEntries, employeeJobInfo, jobGradeLevels, shiftsById, conflicts);
        DetectDoubleBooking(rosterPeriodId, filledEntries, conflicts);
        DetectRestAndConsecutiveDayViolations(
            rosterPeriodId, filledEntries, shiftsById, TimeSpan.FromHours((double)minimumRestHours), maxConsecutiveDays, conflicts);
        await DetectExpiredCompetenciesAsync(dbContext, rosterPeriodId, employeeIds, conflicts, cancellationToken);
        await DetectInvalidCredentialsAsync(
            dbContext, businessRuleEvaluationService, dateTimeProvider, rosterPeriodId, employeeIds, conflicts, cancellationToken);

        foreach (var conflict in conflicts)
            await conflictRepository.AddAsync(conflict, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(conflicts.Count);
    }

    private sealed record EmployeeJobInfo(Guid EmployeeId, Guid JobId, Guid? JobGradeId);

    private static void DetectUnderstaffing(
        RosterPeriod period,
        List<RosterRequirement> requirements,
        List<RosterEntry> filledEntries,
        List<EmployeeJobInfo> employeeJobInfo,
        Dictionary<Guid, int> jobGradeLevels,
        Dictionary<Guid, Shift> shiftsById,
        List<RosterConflict> conflicts)
    {
        for (var date = period.PeriodStart; date <= period.PeriodEnd; date = date.AddDays(1))
        {
            foreach (var requirement in requirements)
            {
                if (requirement.DayOfWeek is not null && requirement.DayOfWeek != date.DayOfWeek)
                    continue;

                var matchingCount = filledEntries
                    .Where(e => e.EntryDate == date && e.ShiftId == requirement.ShiftId)
                    .Count(e =>
                    {
                        var info = employeeJobInfo.FirstOrDefault(x => x.EmployeeId == e.EmployeeId);

                        if (info is null || info.JobId != requirement.JobId)
                            return false;

                        if (requirement.MinimumJobGradeLevel is null)
                            return true;

                        return info.JobGradeId is not null
                            && jobGradeLevels.TryGetValue(info.JobGradeId.Value, out var level)
                            && level >= requirement.MinimumJobGradeLevel;
                    });

                if (matchingCount >= requirement.MinimumCount)
                    continue;

                var severity = matchingCount == 0 ? RosterConflictSeverity.Blocking : RosterConflictSeverity.Critical;
                var shiftName = shiftsById.TryGetValue(requirement.ShiftId, out var shift) ? shift.Name : "shift";

                conflicts.Add(RosterConflict.Create(
                    period.Id, null, null, RosterConflictType.Understaffing, severity,
                    $"{date:yyyy-MM-dd} {shiftName}: {matchingCount}/{requirement.MinimumCount} required staff scheduled."));
            }
        }
    }

    private static void DetectDoubleBooking(Guid rosterPeriodId, List<RosterEntry> filledEntries, List<RosterConflict> conflicts)
    {
        foreach (var group in filledEntries.GroupBy(e => new { e.EmployeeId, e.EntryDate }))
        {
            var groupEntries = group.ToList();

            if (groupEntries.Count <= 1)
                continue;

            foreach (var entry in groupEntries)
            {
                conflicts.Add(RosterConflict.Create(
                    rosterPeriodId, entry.Id, entry.EmployeeId, RosterConflictType.DoubleBooking, RosterConflictSeverity.Blocking,
                    $"Employee has {groupEntries.Count} shifts scheduled on {group.Key.EntryDate:yyyy-MM-dd}."));
            }
        }
    }

    private static void DetectRestAndConsecutiveDayViolations(
        Guid rosterPeriodId, List<RosterEntry> filledEntries, Dictionary<Guid, Shift> shiftsById,
        TimeSpan minimumRestBetweenShifts, int maxConsecutiveDays, List<RosterConflict> conflicts)
    {
        foreach (var employeeGroup in filledEntries.GroupBy(e => e.EmployeeId!.Value))
        {
            var sorted = employeeGroup.OrderBy(e => e.EntryDate).ToList();
            var consecutiveRun = 1;

            for (var i = 1; i < sorted.Count; i++)
            {
                consecutiveRun = sorted[i].EntryDate == sorted[i - 1].EntryDate.AddDays(1) ? consecutiveRun + 1 : 1;

                if (consecutiveRun > maxConsecutiveDays)
                {
                    conflicts.Add(RosterConflict.Create(
                        rosterPeriodId, sorted[i].Id, employeeGroup.Key, RosterConflictType.MaxConsecutiveShiftViolation, RosterConflictSeverity.Warning,
                        $"Employee has {consecutiveRun} consecutive scheduled days ending {sorted[i].EntryDate:yyyy-MM-dd} (maximum {maxConsecutiveDays})."));
                }

                if (!shiftsById.TryGetValue(sorted[i - 1].ShiftId, out var previousShift) || !shiftsById.TryGetValue(sorted[i].ShiftId, out var currentShift))
                    continue;

                var previousEnd = ComputeShiftEnd(sorted[i - 1].EntryDate, previousShift);
                var currentStart = ComputeShiftStart(sorted[i].EntryDate, currentShift);
                var rest = currentStart - previousEnd;

                if (rest >= TimeSpan.Zero && rest < minimumRestBetweenShifts)
                {
                    conflicts.Add(RosterConflict.Create(
                        rosterPeriodId, sorted[i].Id, employeeGroup.Key, RosterConflictType.RestViolation, RosterConflictSeverity.Critical,
                        $"Only {rest.TotalHours:0.#} hours of rest before the {sorted[i].EntryDate:yyyy-MM-dd} shift (minimum {minimumRestBetweenShifts.TotalHours:0})."));
                }
            }
        }
    }

    private static async Task DetectExpiredCompetenciesAsync(
        IApplicationDbContext dbContext, Guid rosterPeriodId, List<Guid> employeeIds, List<RosterConflict> conflicts, CancellationToken cancellationToken)
    {
        var expired = await (
            from ec in dbContext.EmployeeCompetencies.AsNoTracking()
            where employeeIds.Contains(ec.EmployeeId) && ec.Status == CompetencyAssessmentResult.Expired
            join c in dbContext.Competencies.AsNoTracking() on ec.CompetencyId equals c.Id
            select new { ec.EmployeeId, CompetencyName = c.Name })
            .ToListAsync(cancellationToken);

        foreach (var item in expired)
        {
            conflicts.Add(RosterConflict.Create(
                rosterPeriodId, null, item.EmployeeId, RosterConflictType.ExpiredCompetency, RosterConflictSeverity.Warning,
                $"Employee's '{item.CompetencyName}' competency is expired."));
        }
    }

    private static async Task DetectInvalidCredentialsAsync(
        IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider,
        Guid rosterPeriodId, List<Guid> employeeIds, List<RosterConflict> conflicts, CancellationToken cancellationToken)
    {
        var complianceHandler = new GetEmployeeCredentialComplianceQueryHandler(dbContext, businessRuleEvaluationService, dateTimeProvider);
        var mandatoryCategoriesByEmployee = new Dictionary<Guid, HashSet<string>>();

        foreach (var employeeId in employeeIds)
        {
            var complianceResult = await complianceHandler.Handle(new GetEmployeeCredentialComplianceQuery(employeeId), cancellationToken);

            if (complianceResult.IsFailure)
                continue;

            mandatoryCategoriesByEmployee[employeeId] = complianceResult.Value.RequiredCredentials
                .Select(i => i.CredentialCategory)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var gap in complianceResult.Value.RequiredCredentials.Where(i => !i.IsCompliant))
            {
                conflicts.Add(RosterConflict.Create(
                    rosterPeriodId, null, employeeId, RosterConflictType.InvalidCredential, RosterConflictSeverity.Blocking,
                    $"Employee is missing a valid, current '{gap.CredentialCategory}' credential ({gap.GapReason}) required for their job -- roster cannot be published until resolved."));
            }
        }

        // Any OTHER current credential that is unusable but not actually mandatory for this employee's job
        // stays informational -- still worth HR's attention, never blocks publish. Excludes categories
        // already reported above to avoid a contradictory Blocking+Information pair for the same underlying
        // gap, and that exclusion is by CATEGORY over every required category of the employee, which is why
        // widening the query below cannot reintroduce the pair: a date-lapsed mandatory credential is still
        // skipped here and still reported as Blocking above.
        //
        // "Unusable" now includes a credential whose expiry date has passed while its status still says
        // Verified (HIS-241). Status alone missed those, because Expired is only ever set by hand from
        // CredentialsController -- so this branch reported the credentials somebody had already noticed and
        // stayed silent about the ones nobody had.
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var currentInvalidCredentials = await (
            from c in dbContext.Credentials.AsNoTracking()
            where employeeIds.Contains(c.EmployeeId) && c.IsCurrentVersion
                && (c.Status == CredentialVerificationStatus.Expired || c.Status == CredentialVerificationStatus.Suspended || c.Status == CredentialVerificationStatus.Revoked
                    || (c.ExpiryDate != null && c.ExpiryDate < today))
            select new { c.EmployeeId, c.CredentialNumber, c.Category, c.Status, c.ExpiryDate })
            .ToListAsync(cancellationToken);

        foreach (var item in currentInvalidCredentials)
        {
            if (mandatoryCategoriesByEmployee.TryGetValue(item.EmployeeId, out var mandatory) && mandatory.Contains(item.Category.ToString()))
                continue;

            // The message says WHICH of the two it is, and the second half names the gap itself: a lapsed
            // credential still recorded as Verified is HR's cue to mark it expired, which is the only way
            // that status ever changes.
            var reason = item.Status is CredentialVerificationStatus.Expired
                or CredentialVerificationStatus.Suspended or CredentialVerificationStatus.Revoked
                ? $"is {item.Status}"
                : $"expired on {item.ExpiryDate:yyyy-MM-dd} and is still recorded as {item.Status}";

            conflicts.Add(RosterConflict.Create(
                rosterPeriodId, null, item.EmployeeId, RosterConflictType.InvalidCredential, RosterConflictSeverity.Information,
                $"Employee's credential '{item.CredentialNumber}' {reason}."));
        }
    }

    internal static DateTime ComputeShiftStart(DateOnly date, Shift shift) => date.ToDateTime(shift.StartTime);

    internal static DateTime ComputeShiftEnd(DateOnly date, Shift shift)
    {
        var start = date.ToDateTime(shift.StartTime);
        var span = shift.CrossesMidnight
            ? shift.EndTime.ToTimeSpan() + TimeSpan.FromDays(1) - shift.StartTime.ToTimeSpan()
            : shift.EndTime.ToTimeSpan() - shift.StartTime.ToTimeSpan();

        return start + span;
    }
}
