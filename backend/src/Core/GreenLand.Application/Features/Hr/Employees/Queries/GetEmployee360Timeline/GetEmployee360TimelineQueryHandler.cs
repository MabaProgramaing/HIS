using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetEmployee360Timeline;

/// <summary>
/// Each category is gated on its own module's existing read permission -- unlike EssController's composed
/// self-service handlers (which deliberately never re-check an underlying module's stricter permission
/// because it's always the caller's own data), this view can surface another employee's data across many
/// modules, so re-checking each source's own permission here is what keeps this aggregate view from
/// accidentally exposing what a module's own controller would otherwise gate (spec §176/§124 discipline).
/// Compensation figures and disciplinary case notes are the two areas Phase 16/§204 specifically restricted
/// elsewhere; this handler gates the whole Compensation/Disciplinary category on that same permission rather
/// than re-exposing amounts/notes to a caller who lacks it.
/// </summary>
public sealed class GetEmployee360TimelineQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetEmployee360TimelineQuery, Result<IReadOnlyList<Employee360TimelineEntryDto>>>
{
    public async Task<Result<IReadOnlyList<Employee360TimelineEntryDto>>> Handle(
        GetEmployee360TimelineQuery request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<IReadOnlyList<Employee360TimelineEntryDto>>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var entries = new List<Employee360TimelineEntryDto>();

        entries.AddRange(await GetAssignmentEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:contracts:read"))
            entries.AddRange(await GetContractEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:credentials:read"))
            entries.AddRange(await GetCredentialEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:privileges:read"))
            entries.AddRange(await GetPrivilegeEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:performance-reviews:read"))
            entries.AddRange(await GetPerformanceReviewEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:training:read"))
            entries.AddRange(await GetTrainingEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:disciplinary:read"))
            entries.AddRange(await GetDisciplinaryEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:leave-requests:read"))
            entries.AddRange(await GetLeaveEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:compensation:read"))
            entries.AddRange(await GetCompensationEntriesAsync(request.EmployeeId, cancellationToken));

        if (currentUser.HasPermission("hr:offboarding:read"))
            entries.AddRange(await GetOffboardingEntriesAsync(request.EmployeeId, cancellationToken));

        var filtered = entries
            .Where(e => (request.FromDate is null || e.Date >= request.FromDate) && (request.ToDate is null || e.Date <= request.ToDate))
            .OrderBy(e => e.Date).ThenBy(e => e.Category).ThenBy(e => e.Title)
            .ToList();

        return Result.Success<IReadOnlyList<Employee360TimelineEntryDto>>(filtered);
    }

    private async Task<List<Employee360TimelineEntryDto>> GetAssignmentEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from a in dbContext.EmploymentAssignments.AsNoTracking()
            where a.EmployeeId == employeeId
            join p in dbContext.Positions.AsNoTracking() on a.PositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            select new { a.Id, a.EffectiveFrom, a.ChangeType, JobName = j.Name, PositionCode = p.Code })
            .ToListAsync(cancellationToken);

        return rows.Select(a => new Employee360TimelineEntryDto(
            a.EffectiveFrom, "EmploymentAssignment",
            a.ChangeType is null
                ? $"Assigned to {a.JobName} ({a.PositionCode})"
                : $"{a.ChangeType}: {a.JobName} ({a.PositionCode})",
            nameof(EmploymentAssignment), a.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetContractEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId)
            .Select(c => new { c.Id, c.StartDate, c.ContractType, c.Version, c.Status })
            .ToListAsync(cancellationToken);

        return rows.Select(c => new Employee360TimelineEntryDto(
            c.StartDate, "EmploymentContract", $"Employment contract: {c.ContractType} v{c.Version} ({c.Status})",
            nameof(EmploymentContract), c.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetCredentialEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && (c.VerificationDate != null || c.IssueDate != null))
            .Select(c => new { c.Id, c.VerificationDate, c.IssueDate, c.Category, c.Status })
            .ToListAsync(cancellationToken);

        return rows.Select(c => new Employee360TimelineEntryDto(
            c.VerificationDate is not null ? DateOnly.FromDateTime(c.VerificationDate.Value.UtcDateTime) : c.IssueDate!.Value,
            "Credential", $"Credential {c.Status}: {c.Category}", nameof(Credential), c.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetPrivilegeEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from h in dbContext.PrivilegeHistories.AsNoTracking()
            where h.EmployeeId == employeeId
            join p in dbContext.ClinicalPrivileges.AsNoTracking() on h.ClinicalPrivilegeId equals p.Id
            select new { h.Id, h.EffectiveFrom, h.Status, PrivilegeName = p.Name })
            .ToListAsync(cancellationToken);

        return rows.Select(h => new Employee360TimelineEntryDto(
            h.EffectiveFrom, "Privilege", $"Privilege {h.Status}: {h.PrivilegeName}", nameof(PrivilegeHistory), h.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetPerformanceReviewEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PerformanceReviews.AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.SubmittedAt != null)
            .Select(r => new { r.Id, r.SubmittedAt, r.ReviewType, r.OverallScore })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new Employee360TimelineEntryDto(
            DateOnly.FromDateTime(r.SubmittedAt!.Value.UtcDateTime), "PerformanceReview",
            $"Performance review submitted: {r.ReviewType} (score {r.OverallScore})", nameof(PerformanceReview), r.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetTrainingEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from e in dbContext.TrainingEnrollments.AsNoTracking()
            where e.EmployeeId == employeeId && e.CompletionDate != null
            join s in dbContext.TrainingSessions.AsNoTracking() on e.SessionId equals s.Id
            join c in dbContext.TrainingCourses.AsNoTracking() on s.CourseId equals c.Id
            select new { e.Id, e.CompletionDate, e.Status, CourseName = c.Name })
            .ToListAsync(cancellationToken);

        return rows.Select(e => new Employee360TimelineEntryDto(
            e.CompletionDate!.Value, "Training", $"Training {e.Status}: {e.CourseName}", nameof(TrainingEnrollment), e.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetDisciplinaryEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.DisciplinaryCases.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId)
            .Select(c => new { c.Id, c.IncidentDate, c.Severity, c.Status })
            .ToListAsync(cancellationToken);

        return rows.Select(c => new Employee360TimelineEntryDto(
            c.IncidentDate, "Disciplinary", $"Disciplinary case ({c.Severity}): {c.Status}", nameof(DisciplinaryCase), c.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetLeaveEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from r in dbContext.LeaveRequests.AsNoTracking()
            where r.EmployeeId == employeeId && r.Status == LeaveRequestStatus.Approved
            join t in dbContext.LeaveTypes.AsNoTracking() on r.LeaveTypeId equals t.Id
            select new { r.Id, r.StartDate, r.TotalDays, LeaveTypeName = t.Name })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new Employee360TimelineEntryDto(
            r.StartDate, "Leave", $"Leave approved: {r.LeaveTypeName} ({r.TotalDays} day(s))", nameof(LeaveRequest), r.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetCompensationEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.CompensationChangeRequests.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && c.Status == CompensationRequestStatus.Approved)
            .Select(c => new { c.Id, c.EffectiveDate, c.CurrentSalary, c.ProposedSalary })
            .ToListAsync(cancellationToken);

        return rows.Select(c => new Employee360TimelineEntryDto(
            c.EffectiveDate, "Compensation", $"Compensation change approved: {c.CurrentSalary:0.##} -> {c.ProposedSalary:0.##}",
            nameof(CompensationChangeRequest), c.Id)).ToList();
    }

    private async Task<List<Employee360TimelineEntryDto>> GetOffboardingEntriesAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.OffboardingCases.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId)
            .Select(c => new { c.Id, c.NoticeDate, c.TerminationReason, c.Status, c.ClosedAt })
            .ToListAsync(cancellationToken);

        var entries = new List<Employee360TimelineEntryDto>();

        foreach (var c in rows)
        {
            entries.Add(new Employee360TimelineEntryDto(
                c.NoticeDate, "Offboarding", $"Offboarding initiated: {c.TerminationReason}", nameof(OffboardingCase), c.Id));

            if (c.ClosedAt is not null)
            {
                entries.Add(new Employee360TimelineEntryDto(
                    DateOnly.FromDateTime(c.ClosedAt.Value.UtcDateTime), "Offboarding", "Offboarding case closed", nameof(OffboardingCase), c.Id));
            }
        }

        return entries;
    }
}
