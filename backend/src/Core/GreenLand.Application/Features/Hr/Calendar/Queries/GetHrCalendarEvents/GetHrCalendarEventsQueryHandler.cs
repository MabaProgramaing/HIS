using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calendar.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Calendar.Queries.GetHrCalendarEvents;

/// <summary>
/// Spec §104's HR Calendar. Every category is queried live from its own real source table (never a stored
/// calendar/event table -- there is nothing here to duplicate what <see cref="PublicHoliday"/>/
/// <see cref="PayrollRun"/>/etc. already hold), the same live-computed-aggregation approach
/// <c>WorkforcePlanningCalculator</c>/<c>WorkforceCostingCalculator</c> use. This is 9 independent EF queries
/// composed in C#, not one hand-written SQL UNION, so each source keeps its own natural filters/joins
/// (a roster period's facility comes via its OrgUnit, a credential's via its Employee's current Position,
/// etc.) instead of forcing every source into one shared join shape. <see cref="PerformanceReviewCycle"/> has
/// no facility concept anywhere in this codebase, so that category ignores <see cref="GetHrCalendarEventsQuery.FacilityId"/>
/// entirely and always reports a null <see cref="HrCalendarEventDto.FacilityId"/>.
/// </summary>
public sealed class GetHrCalendarEventsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetHrCalendarEventsQuery, Result<IReadOnlyList<HrCalendarEventDto>>>
{
    private static readonly RosterPeriodStatus[] SurfacedRosterStatuses =
        [RosterPeriodStatus.Published, RosterPeriodStatus.Modified, RosterPeriodStatus.Locked, RosterPeriodStatus.Closed];

    private static readonly ProbationStatus[] OpenProbationStatuses =
        [ProbationStatus.InProgress, ProbationStatus.Extended, ProbationStatus.ImprovementPlan];

    public async Task<Result<IReadOnlyList<HrCalendarEventDto>>> Handle(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var events = new List<HrCalendarEventDto>();

        if (Wants(request, HrCalendarEventCategory.PublicHoliday))
            events.AddRange(await GetPublicHolidayEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.PayrollPeriod))
            events.AddRange(await GetPayrollPeriodEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.RosterPeriod))
            events.AddRange(await GetRosterPeriodEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.Training))
            events.AddRange(await GetTrainingEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.Interview))
            events.AddRange(await GetInterviewEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.ContractExpiration))
            events.AddRange(await GetContractExpirationEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.CredentialExpiration))
            events.AddRange(await GetCredentialExpirationEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.PerformanceCycle))
            events.AddRange(await GetPerformanceCycleEventsAsync(request, cancellationToken));

        if (Wants(request, HrCalendarEventCategory.ProbationReview))
            events.AddRange(await GetProbationReviewEventsAsync(request, cancellationToken));

        return Result.Success<IReadOnlyList<HrCalendarEventDto>>(
            events.OrderBy(e => e.Date).ThenBy(e => e.Category).ThenBy(e => e.Title).ToList());
    }

    private static bool Wants(GetHrCalendarEventsQuery request, string category) =>
        request.Categories is null || request.Categories.Count == 0 || request.Categories.Contains(category, StringComparer.OrdinalIgnoreCase);

    private async Task<List<HrCalendarEventDto>> GetPublicHolidayEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PublicHolidays.AsNoTracking()
            .Where(h => h.IsActive && h.HolidayDate >= request.From && h.HolidayDate <= request.To);

        if (request.FacilityId is not null)
            query = query.Where(h => h.FacilityId == null || h.FacilityId == request.FacilityId);

        var rows = await query
            .Select(h => new { h.Id, h.HolidayDate, h.Name, h.FacilityId })
            .ToListAsync(cancellationToken);

        return rows.Select(h => new HrCalendarEventDto(
            h.HolidayDate, null, HrCalendarEventCategory.PublicHoliday, $"Holiday: {h.Name}",
            nameof(PublicHoliday), h.Id, h.FacilityId)).ToList();
    }

    // Cancelled/Rejected runs never processed this period; every other status (including Draft) still
    // represents a real payroll period on the calendar.
    private async Task<List<HrCalendarEventDto>> GetPayrollPeriodEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollRuns.AsNoTracking()
            .Where(r => r.Status != PayrollRunStatus.Cancelled && r.Status != PayrollRunStatus.Rejected
                && r.PayPeriodStart <= request.To && r.PayPeriodEnd >= request.From);

        if (request.FacilityId is not null)
            query = query.Where(r => r.FacilityId == null || r.FacilityId == request.FacilityId);

        var rows = await query
            .Select(r => new { r.Id, r.PayrollRunNumber, r.PayPeriodStart, r.PayPeriodEnd, r.FacilityId })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new HrCalendarEventDto(
            r.PayPeriodStart, r.PayPeriodEnd, HrCalendarEventCategory.PayrollPeriod,
            $"Payroll: {r.PayrollRunNumber} ({r.PayPeriodStart:yyyy-MM-dd} - {r.PayPeriodEnd:yyyy-MM-dd})",
            nameof(PayrollRun), r.Id, r.FacilityId)).ToList();
    }

    // Draft/Review/Approval rosters are still internal working drafts; only Published-or-later is
    // something the wider organization should see on a shared calendar.
    private async Task<List<HrCalendarEventDto>> GetRosterPeriodEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from rp in dbContext.RosterPeriods.AsNoTracking()
            where SurfacedRosterStatuses.Contains(rp.Status) && rp.PeriodStart <= request.To && rp.PeriodEnd >= request.From
            join u in dbContext.OrgUnits.AsNoTracking() on rp.OrgUnitId equals u.Id
            select new { rp.Id, rp.PeriodStart, rp.PeriodEnd, OrgUnitName = u.Name, u.FacilityId };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.Select(r => new HrCalendarEventDto(
            r.PeriodStart, r.PeriodEnd, HrCalendarEventCategory.RosterPeriod,
            $"Roster: {r.OrgUnitName} ({r.PeriodStart:yyyy-MM-dd} - {r.PeriodEnd:yyyy-MM-dd})",
            nameof(RosterPeriod), r.Id, r.FacilityId)).ToList();
    }

    private async Task<List<HrCalendarEventDto>> GetTrainingEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from s in dbContext.TrainingSessions.AsNoTracking()
            where s.Status != TrainingSessionStatus.Cancelled && s.StartDate <= request.To && s.EndDate >= request.From
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new { s.Id, s.StartDate, s.EndDate, s.Location, CourseName = c.Name, c.FacilityId };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == null || x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.Select(s => new HrCalendarEventDto(
            s.StartDate, s.EndDate, HrCalendarEventCategory.Training,
            s.Location is null ? $"Training: {s.CourseName}" : $"Training: {s.CourseName} ({s.Location})",
            nameof(TrainingSession), s.Id, s.FacilityId)).ToList();
    }

    private async Task<List<HrCalendarEventDto>> GetInterviewEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from i in dbContext.Interviews.AsNoTracking()
            where i.Status != InterviewStatus.Cancelled
            join a in dbContext.JobApplications.AsNoTracking() on i.ApplicationId equals a.Id
            join cand in dbContext.Candidates.AsNoTracking() on a.CandidateId equals cand.Id
            join req in dbContext.RecruitmentRequisitions.AsNoTracking() on a.RequisitionId equals req.Id
            join p in dbContext.Positions.AsNoTracking() on req.PositionId equals p.Id
            select new
            {
                i.Id, i.ScheduledAt, CandidateFirstName = cand.Name.FirstName, CandidateLastName = cand.Name.LastName, p.FacilityId
            };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        var fromUtc = new DateTimeOffset(request.From.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(request.To.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        // Relational comparisons on DateTimeOffset (ScheduledAt >= / <=) aren't translatable against SQLite,
        // the provider this codebase's own integration tests run against -- Npgsql handles them fine in
        // production, but filtering the already Status/Facility-narrowed rows here keeps this query
        // portable across both providers instead of only working against one of them.
        return rows
            .Where(i => i.ScheduledAt >= fromUtc && i.ScheduledAt <= toUtc)
            .Select(i => new HrCalendarEventDto(
                DateOnly.FromDateTime(i.ScheduledAt.UtcDateTime), null, HrCalendarEventCategory.Interview,
                $"Interview: {i.CandidateFirstName} {i.CandidateLastName} at {i.ScheduledAt.UtcDateTime:HH:mm} UTC",
                nameof(Interview), i.Id, i.FacilityId))
            .ToList();
    }

    private async Task<List<HrCalendarEventDto>> GetContractExpirationEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from c in dbContext.EmploymentContracts.AsNoTracking()
            where c.Status == ContractStatus.Active && c.EndDate != null && c.EndDate >= request.From && c.EndDate <= request.To
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on c.PositionId equals p.Id
            select new { c.Id, EndDate = c.EndDate!.Value, FirstName = e.Name.FirstName, LastName = e.Name.LastName, p.FacilityId };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.Select(c => new HrCalendarEventDto(
            c.EndDate, null, HrCalendarEventCategory.ContractExpiration, $"Contract expiring: {c.FirstName} {c.LastName}",
            nameof(EmploymentContract), c.Id, c.FacilityId)).ToList();
    }

    // Same "still meaningfully expiring" definition GetExpiringCredentialsQueryHandler already uses --
    // IsCurrentVersion plus Verified/Expiring, never a Draft/Rejected/Suspended/Revoked row.
    private async Task<List<HrCalendarEventDto>> GetCredentialExpirationEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from cr in dbContext.Credentials.AsNoTracking()
            where cr.IsCurrentVersion
                && (cr.Status == CredentialVerificationStatus.Verified || cr.Status == CredentialVerificationStatus.Expiring)
                && cr.ExpiryDate != null && cr.ExpiryDate >= request.From && cr.ExpiryDate <= request.To
            join e in dbContext.Employees.AsNoTracking() on cr.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new
            {
                cr.Id, ExpiryDate = cr.ExpiryDate!.Value, cr.Category, FirstName = e.Name.FirstName, LastName = e.Name.LastName, p.FacilityId
            };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.Select(c => new HrCalendarEventDto(
            c.ExpiryDate, null, HrCalendarEventCategory.CredentialExpiration,
            $"Credential expiring: {c.FirstName} {c.LastName} ({c.Category})",
            nameof(Credential), c.Id, c.FacilityId)).ToList();
    }

    private async Task<List<HrCalendarEventDto>> GetPerformanceCycleEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PerformanceReviewCycles.AsNoTracking()
            .Where(pc => pc.StartDate <= request.To && pc.EndDate >= request.From)
            .Select(pc => new { pc.Id, pc.Name, pc.StartDate, pc.EndDate })
            .ToListAsync(cancellationToken);

        return rows.Select(pc => new HrCalendarEventDto(
            pc.StartDate, pc.EndDate, HrCalendarEventCategory.PerformanceCycle,
            $"Performance Cycle: {pc.Name} ({pc.StartDate:yyyy-MM-dd} - {pc.EndDate:yyyy-MM-dd})",
            nameof(PerformanceReviewCycle), pc.Id, null)).ToList();
    }

    private async Task<List<HrCalendarEventDto>> GetProbationReviewEventsAsync(GetHrCalendarEventsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from pr in dbContext.ProbationRecords.AsNoTracking()
            where OpenProbationStatuses.Contains(pr.Status) && pr.CurrentEndDate >= request.From && pr.CurrentEndDate <= request.To
            join e in dbContext.Employees.AsNoTracking() on pr.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { pr.Id, pr.CurrentEndDate, FirstName = e.Name.FirstName, LastName = e.Name.LastName, p.FacilityId };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.Select(pr => new HrCalendarEventDto(
            pr.CurrentEndDate, null, HrCalendarEventCategory.ProbationReview, $"Probation review due: {pr.FirstName} {pr.LastName}",
            nameof(ProbationRecord), pr.Id, pr.FacilityId)).ToList();
    }
}
