using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards;

public sealed record CredentialComplianceResultDto(int TotalCredentials, int VerifiedCredentials, decimal? CompliancePercent);

public sealed record TrainingComplianceResultDto(int TotalApplicableCourses, int CompletedCourses, int MissingCourses, decimal? CompliancePercent, decimal? GapPercent);

/// <summary>
/// Two figures the Executive HR Dashboard (spec §116), Clinical Workforce Dashboard (spec §117), and
/// Predictive Analytics' Training Gap (spec §119) all need -- extracted here so all three genuinely reuse
/// one computation each (this build's "one real computation per figure" convention -- see
/// <c>WorkforcePlanningCalculator</c>) instead of three independent re-derivations.
/// </summary>
public static class DashboardMetrics
{
    /// <summary>Dashboards read a bounded number of employees for these in-memory aggregates -- a hospital's
    /// active headcount is not expected to exceed this in practice, and it keeps the underlying query's
    /// materialized result set predictable.</summary>
    private const int MaxScopedEmployees = 5000;

    /// <summary>Percent of an active employee's current-version <see cref="Credential"/> rows that are
    /// <see cref="CredentialVerificationStatus.Verified"/> -- the same data source
    /// <c>GetExpiringCredentialsQueryHandler</c> reads (current-version credentials), just not restricted to
    /// an expiry window.</summary>
    public static async Task<CredentialComplianceResultDto> ComputeCredentialComplianceAsync(
        IApplicationDbContext dbContext, Guid? facilityId, CancellationToken cancellationToken)
    {
        var query =
            from c in dbContext.Credentials.AsNoTracking()
            where c.IsCurrentVersion
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            where e.IsActive
            select new { c.Status, EmployeeId = e.Id, e.CurrentPositionId };

        if (facilityId is not null)
        {
            query =
                from x in query
                join p in dbContext.Positions.AsNoTracking() on x.CurrentPositionId equals p.Id
                where p.FacilityId == facilityId
                select x;
        }

        var statuses = await query.Select(x => x.Status).ToListAsync(cancellationToken);
        var total = statuses.Count;
        var verified = statuses.Count(s => s == CredentialVerificationStatus.Verified);

        return new CredentialComplianceResultDto(total, verified, total == 0 ? null : Math.Round(verified * 100m / total, 1));
    }

    /// <summary>Flattens <c>GetTrainingComplianceMatrixQueryHandler</c>'s employee x course matrix (invoked
    /// directly, not via MediatR -- see <see cref="Reports.Queries.GetTrainingReport.GetTrainingReportQuery"/>'s
    /// doc comment for why) into Completed% (compliance) and Missing% (gap) across every applicable
    /// (employee, mandatory course) assignment in scope.</summary>
    public static async Task<TrainingComplianceResultDto> ComputeTrainingComplianceAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, Guid? orgUnitId, Guid? facilityId, CancellationToken cancellationToken)
    {
        var handler = new GetTrainingComplianceMatrixQueryHandler(dbContext, dateTimeProvider);
        var result = await handler.Handle(new GetTrainingComplianceMatrixQuery(orgUnitId, facilityId, 1, MaxScopedEmployees), cancellationToken);

        if (result.IsFailure)
            return new TrainingComplianceResultDto(0, 0, 0, null, null);

        var courseStatuses = result.Value.Items.SelectMany(e => e.Courses).Select(c => c.Status).ToList();
        var total = courseStatuses.Count;
        var completed = courseStatuses.Count(s => s == "Completed");
        var missing = courseStatuses.Count(s => s == "Missing");

        return new TrainingComplianceResultDto(total, completed, missing,
            total == 0 ? null : Math.Round(completed * 100m / total, 1),
            total == 0 ? null : Math.Round(missing * 100m / total, 1));
    }
}
