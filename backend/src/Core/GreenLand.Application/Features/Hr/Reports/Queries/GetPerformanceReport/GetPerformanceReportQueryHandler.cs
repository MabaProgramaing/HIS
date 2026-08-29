using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPerformanceReport;

/// <summary>
/// Performance Reports (spec §114). RatingDistribution/DepartmentPerformance/HighPerformers/LowPerformers all
/// read a review's "effective" score -- the latest <see cref="CalibrationAdjustment.AdjustedScore"/> recorded
/// against it if one exists, else <see cref="PerformanceReview.OverallScore"/> -- the exact read-time fallback
/// <see cref="CalibrationAdjustment"/>'s own doc comment prescribes, so a calibrated score is never silently
/// ignored. Only <see cref="PerformanceReviewStatus.Submitted"/>/<see cref="PerformanceReviewStatus.Acknowledged"/>
/// reviews have a non-null <see cref="PerformanceReview.OverallScore"/>, so every cycle-scoped sub-type is
/// implicitly restricted to those two statuses.
/// </summary>
public sealed class GetPerformanceReportQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetPerformanceReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeScope(Guid Id, string Name, string EmployeeNumber, Guid OrgUnitId, string OrgUnitName, Guid FacilityId);

    public async Task<Result<ReportResultDto>> Handle(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        return request.ReportType switch
        {
            PerformanceReportType.RatingDistribution => Result.Success(await BuildRatingDistributionAsync(request, cancellationToken)),
            PerformanceReportType.GoalAchievement => Result.Success(await BuildGoalAchievementAsync(request, cancellationToken)),
            PerformanceReportType.DepartmentPerformance => Result.Success(await BuildDepartmentPerformanceAsync(request, cancellationToken)),
            PerformanceReportType.Calibration => Result.Success(await BuildCalibrationAsync(request, cancellationToken)),
            PerformanceReportType.HighPerformers => Result.Success(await BuildPerformersAsync(request, cancellationToken, isHighPerformers: true)),
            PerformanceReportType.LowPerformers => Result.Success(await BuildPerformersAsync(request, cancellationToken, isHighPerformers: false)),
            PerformanceReportType.Pip => Result.Success(await BuildPipAsync(request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported performance report type."))
        };
    }

    private async Task<Dictionary<Guid, EmployeeScope>> GetEmployeeScopeAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var query =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { e, p, u };

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.u.Id == request.OrgUnitId);

        if (request.FacilityId is not null)
            query = query.Where(x => x.p.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.e.Id, x => new EmployeeScope(
            x.e.Id, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.u.Id, x.u.Name, x.p.FacilityId));
    }

    /// <summary>Latest <see cref="CalibrationAdjustment"/> per review, falling back to <see cref="PerformanceReview.OverallScore"/>.</summary>
    private async Task<Dictionary<Guid, decimal>> GetEffectiveScoresAsync(List<PerformanceReview> reviews, CancellationToken cancellationToken)
    {
        var reviewIds = reviews.Select(r => r.Id).ToList();

        var adjustments = await dbContext.CalibrationAdjustments.AsNoTracking()
            .Where(a => reviewIds.Contains(a.PerformanceReviewId))
            .ToListAsync(cancellationToken);

        var latestAdjustment = adjustments
            .GroupBy(a => a.PerformanceReviewId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.AdjustedAt).First().AdjustedScore);

        return reviews.ToDictionary(r => r.Id, r => latestAdjustment.GetValueOrDefault(r.Id, r.OverallScore!.Value));
    }

    private async Task<List<PerformanceReview>> GetScoredReviewsAsync(
        GetPerformanceReportQuery request, Dictionary<Guid, EmployeeScope> scope, CancellationToken cancellationToken)
    {
        return await dbContext.PerformanceReviews.AsNoTracking()
            .Where(r => r.CycleId == request.CycleId
                && (r.Status == PerformanceReviewStatus.Submitted || r.Status == PerformanceReviewStatus.Acknowledged)
                && r.OverallScore != null && scope.Keys.Contains(r.EmployeeId))
            .ToListAsync(cancellationToken);
    }

    private async Task<ReportResultDto> BuildRatingDistributionAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);
        var reviews = await GetScoredReviewsAsync(request, scope, cancellationToken);
        var effectiveScores = await GetEffectiveScoresAsync(reviews, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("band", "Rating Band"), new("employeeCount", "Employees"), new("percentOfTotal", "% of Total")
        };

        // Four fixed 1.0-wide bands spanning PerformanceReview's 1.0-5.0 scale; 5.0 itself falls in the top band.
        string[] bands = ["1.0 - 1.9", "2.0 - 2.9", "3.0 - 3.9", "4.0 - 5.0"];
        var total = reviews.Count;

        var counts = new int[bands.Length];

        foreach (var review in reviews)
        {
            var score = effectiveScores[review.Id];
            var index = (int)Math.Min(bands.Length - 1, Math.Floor(score - PerformanceReview.MinScore));
            counts[Math.Max(0, index)]++;
        }

        var data = bands.Select((band, i) => Row(columns, band, counts[i], total == 0 ? (decimal?)null : Math.Round(counts[i] * 100m / total, 1)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildGoalAchievementAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var goals = await dbContext.PerformanceGoals.AsNoTracking()
            .Where(g => g.CycleId == request.CycleId && scope.Keys.Contains(g.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("goalCount", "Goals"),
            new("completedCount", "Completed"), new("avgProgressPercent", "Avg Progress %"), new("completionRatePercent", "Completion Rate %")
        };

        var data = goals.GroupBy(g => g.EmployeeId).Select(g =>
        {
            var emp = scope[g.Key];
            var goalCount = g.Count();
            var completedCount = g.Count(x => x.Status == PerformanceGoalStatus.Completed);

            return Row(columns, emp.Name, emp.OrgUnitName, goalCount, completedCount,
                Math.Round(g.Average(x => x.ProgressPercent), 1), Math.Round(completedCount * 100m / goalCount, 1));
        }).OrderByDescending(r => r["completionRatePercent"] as decimal? ?? 0);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildDepartmentPerformanceAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);
        var reviews = await GetScoredReviewsAsync(request, scope, cancellationToken);
        var effectiveScores = await GetEffectiveScoresAsync(reviews, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("reviewCount", "Reviews"), new("avgScore", "Avg Score")
        };

        var data = reviews
            .GroupBy(r => scope[r.EmployeeId].OrgUnitName)
            .Select(g => Row(columns, g.Key, g.Count(), Math.Round(g.Average(r => effectiveScores[r.Id]), 2)))
            .OrderByDescending(r => r["avgScore"] as decimal? ?? 0);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildCalibrationAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var sessionsQuery = dbContext.CalibrationSessions.AsNoTracking().Where(s => s.CycleId == request.CycleId);

        if (request.OrgUnitId is not null)
            sessionsQuery = sessionsQuery.Where(s => s.OrgUnitId == request.OrgUnitId);

        if (request.FacilityId is not null)
            sessionsQuery = sessionsQuery.Where(s => s.FacilityId == request.FacilityId);

        var sessions = await sessionsQuery.ToListAsync(cancellationToken);
        var sessionIds = sessions.Select(s => s.Id).ToList();
        var sessionNames = sessions.ToDictionary(s => s.Id, s => s.Name);

        var adjustments = await dbContext.CalibrationAdjustments.AsNoTracking()
            .Where(a => sessionIds.Contains(a.SessionId))
            .ToListAsync(cancellationToken);

        var reviewIds = adjustments.Select(a => a.PerformanceReviewId).Distinct().ToList();
        var reviewEmployees = await dbContext.PerformanceReviews.AsNoTracking()
            .Where(r => reviewIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.EmployeeId, cancellationToken);

        var employeeIds = reviewEmployees.Values.Distinct().ToList();
        var employeeNames = await dbContext.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var adjustedByIds = adjustments.Select(a => a.AdjustedById).Distinct().ToList();
        var adjustedByNames = await dbContext.Employees.AsNoTracking().Where(e => adjustedByIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("session", "Calibration Session"), new("originalScore", "Original Score"),
            new("adjustedScore", "Adjusted Score"), new("delta", "Delta"), new("reason", "Reason"),
            new("adjustedBy", "Adjusted By"), new("adjustedAt", "Adjusted At")
        };

        var data = adjustments.OrderByDescending(a => a.AdjustedAt).Select(a => Row(columns,
            reviewEmployees.TryGetValue(a.PerformanceReviewId, out var empId) ? employeeNames.GetValueOrDefault(empId, "(unknown)") : "(unknown)",
            sessionNames.GetValueOrDefault(a.SessionId, "(unknown)"), a.OriginalScore, a.AdjustedScore, a.AdjustedScore - a.OriginalScore,
            a.Reason, adjustedByNames.GetValueOrDefault(a.AdjustedById, "(unknown)"), a.AdjustedAt));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildPerformersAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken, bool isHighPerformers)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);
        var reviews = await GetScoredReviewsAsync(request, scope, cancellationToken);
        var effectiveScores = await GetEffectiveScoresAsync(reviews, cancellationToken);

        var threshold = isHighPerformers ? request.HighPerformerThreshold : request.LowPerformerThreshold;

        var filtered = isHighPerformers
            ? reviews.Where(r => effectiveScores[r.Id] >= threshold)
            : reviews.Where(r => effectiveScores[r.Id] <= threshold);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("reviewType", "Review Type"),
            new("effectiveScore", "Score"), new("wasCalibrated", "Calibrated")
        };

        var data = filtered
            .Select(r => Row(columns, scope[r.EmployeeId].Name, scope[r.EmployeeId].OrgUnitName, r.ReviewType.ToString(),
                effectiveScores[r.Id], effectiveScores[r.Id] != r.OverallScore))
            .OrderBy(r => isHighPerformers ? -((decimal)r["effectiveScore"]!) : (decimal)r["effectiveScore"]!);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildPipAsync(GetPerformanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var plansQuery = dbContext.PerformanceImprovementPlans.AsNoTracking()
            .Where(p => scope.Keys.Contains(p.EmployeeId));

        if (request.OpenPipsOnly)
            plansQuery = plansQuery.Where(p => p.Outcome == PipOutcome.InProgress || p.Outcome == PipOutcome.Extended);

        var plans = await plansQuery.ToListAsync(cancellationToken);
        var planIds = plans.Select(p => p.Id).ToList();

        var objectives = await dbContext.PipObjectives.AsNoTracking()
            .Where(o => planIds.Contains(o.PlanId))
            .ToListAsync(cancellationToken);

        var objectivesByPlan = objectives.GroupBy(o => o.PlanId).ToDictionary(g => g.Key, g => g.ToList());

        var managerIds = plans.Select(p => p.ManagerId).Distinct().ToList();
        var managerNames = await dbContext.Employees.AsNoTracking().Where(e => managerIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("manager", "Manager"), new("issue", "Issue"),
            new("startDate", "Start Date"), new("endDate", "End Date"), new("outcome", "Outcome"),
            new("objectiveCount", "Objectives"), new("completedObjectiveCount", "Objectives Completed")
        };

        // The Issue narrative is corrective-action detail adjacent to disciplinary territory (spec §106),
        // gated behind the report-wide sensitive-data tier -- Outcome stays visible as a routine status,
        // the same distinction DisciplinaryCaseDto draws between its free-text notes and its status enums.
        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = plans.OrderByDescending(p => p.StartDate).Select(p =>
        {
            var planObjectives = objectivesByPlan.GetValueOrDefault(p.Id, []);

            return Row(columns, scope[p.EmployeeId].Name, scope[p.EmployeeId].OrgUnitName,
                managerNames.GetValueOrDefault(p.ManagerId, "(unknown)"), showSensitive ? p.Issue : ReportResultDto.RedactedPlaceholder,
                p.StartDate, p.EndDate, p.Outcome.ToString(),
                planObjectives.Count, planObjectives.Count(o => o.Status == PipObjectiveStatus.Completed));
        });

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
