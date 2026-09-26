using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards;

public sealed record CredentialComplianceResultDto(int TotalCredentials, int CompliantCredentials, decimal? CompliancePercent);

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
    /// <b>valid today</b>: a usable status <b>and</b> an expiry date that has not passed.
    ///
    /// <para>
    /// <b>The date test is the whole point of HIS-241, and why the stored status alone was not enough.</b>
    /// <c>CredentialVerificationStatus.Expired</c> is reachable from exactly one place —
    /// <c>MarkCredentialExpiredCommand</c>, called from <c>CredentialsController</c> — and no job, schedule or
    /// domain event sets it. <c>CredentialExpiryNotificationJob</c> only notifies. So the status means
    /// <i>"somebody noticed and pressed a button"</i>, and a licence that lapsed last month is still
    /// <c>Verified</c> until they do. Counting stored verdicts made this figure optimistic by exactly the
    /// number of credentials that have lapsed since the last time anybody pressed it — drifting further the
    /// longer nobody does, so least accurate precisely when it matters most.
    /// </para>
    ///
    /// <para>
    /// <b>Nothing unsafe was ever permitted by this</b>, which is why HIS-241 is sized as a measurement fix:
    /// every path that <i>gates</i> a decision already re-decided against the clock —
    /// <c>GetEmployeeCredentialComplianceQueryHandler</c>, <c>ListEligibleForDepartmentQueryHandler</c>,
    /// <c>RosterConflictDetector</c>'s blocking branch (which delegates to the first of those) and
    /// <c>PharmacyCredentialRules.LicencePermits</c>. This was the number an HR manager reads, disagreeing
    /// with all four.
    /// </para>
    ///
    /// <para>
    /// <b><see cref="CredentialVerificationStatus.Expiring"/> counts as compliant, deliberately</b>, because
    /// that is what those four gating paths mean by compliant and a dashboard that used a narrower definition
    /// would contradict them in the other direction. It is <b>inert today</b>: no writer anywhere in the
    /// codebase sets that status — there is no <c>MarkExpiring</c> — so no row can currently hold it. It is
    /// here for agreement, not for an effect.
    /// </para>
    ///
    /// <para>
    /// Same data source as <c>GetExpiringCredentialsQueryHandler</c> (current-version credentials), just not
    /// restricted to an expiry window — and <see cref="ComputeLicenseExpirationCountAsync"/> eleven lines below
    /// has taken an <see cref="IDateTimeProvider"/> and compared dates all along.
    /// </para>
    /// </summary>
    public static async Task<CredentialComplianceResultDto> ComputeCredentialComplianceAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, Guid? facilityId, CancellationToken cancellationToken)
    {
        // Matching GetEmployeeCredentialComplianceQueryHandler's own clock read, since agreeing with that
        // handler is the point of the change.
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var query =
            from c in dbContext.Credentials.AsNoTracking()
            where c.IsCurrentVersion
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            where e.IsActive
            select new { c.Status, c.ExpiryDate, EmployeeId = e.Id, e.CurrentPositionId };

        if (facilityId is not null)
        {
            query =
                from x in query
                join p in dbContext.Positions.AsNoTracking() on x.CurrentPositionId equals p.Id
                where p.FacilityId == facilityId
                select x;
        }

        var credentials = await query.Select(x => new { x.Status, x.ExpiryDate }).ToListAsync(cancellationToken);
        var total = credentials.Count;

        var compliant = credentials.Count(c =>
            c.Status is CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring
            && (c.ExpiryDate is null || c.ExpiryDate >= today));

        return new CredentialComplianceResultDto(total, compliant, total == 0 ? null : Math.Round(compliant * 100m / total, 1));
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

    /// <summary>Count of current-version professional-license <see cref="Credential"/> rows expiring within
    /// <paramref name="daysAhead"/> days -- extracted from the Clinical Workforce Dashboard's own original
    /// computation (spec §117) so the Compliance Dashboard (spec §174) genuinely reuses it instead of
    /// re-deriving the same "license expiring soon" query a second time.</summary>
    public static async Task<int> ComputeLicenseExpirationCountAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, Guid? facilityId, int daysAhead, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(daysAhead);

        var query =
            from c in dbContext.Credentials.AsNoTracking()
            where c.IsCurrentVersion && c.Category == CredentialCategory.ProfessionalLicense
                && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                && c.ExpiryDate != null && c.ExpiryDate >= today && c.ExpiryDate <= horizon
            select c;

        if (facilityId is not null)
        {
            query =
                from c in query
                join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
                join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
                where p.FacilityId == facilityId
                select c;
        }

        return await query.CountAsync(cancellationToken);
    }

    /// <summary>Percent of titer-tested <see cref="VaccinationRecord"/> doses confirming immunity (spec §174's
    /// Vaccinations bullet) -- the same "status field ratio" shape as <see cref="ComputeCredentialComplianceAsync"/>,
    /// using <see cref="VaccinationRecord.ImmunityStatus"/> as this entity's analog of
    /// <see cref="CredentialVerificationStatus"/>. Scoped to doses with a recorded titer result only: most
    /// administered vaccines (e.g. an annual flu shot) never get a titer test at all, so counting every dose
    /// in the denominator would misrepresent "no titer needed" doses as "immunity unconfirmed."</summary>
    public static async Task<decimal?> ComputeVaccinationComplianceAsync(
        IApplicationDbContext dbContext, Guid? facilityId, CancellationToken cancellationToken)
    {
        var query =
            from v in dbContext.VaccinationRecords.AsNoTracking()
            where v.TiterResult != null
            join e in dbContext.Employees.AsNoTracking() on v.EmployeeId equals e.Id
            where e.IsActive
            select new { v.ImmunityStatus, e.CurrentPositionId };

        if (facilityId is not null)
        {
            query =
                from x in query
                join p in dbContext.Positions.AsNoTracking() on x.CurrentPositionId equals p.Id
                where p.FacilityId == facilityId
                select x;
        }

        var statuses = await query.Select(x => x.ImmunityStatus).ToListAsync(cancellationToken);
        var total = statuses.Count;
        var immune = statuses.Count(s => s == ImmunityStatus.Immune);

        return total == 0 ? null : Math.Round(immune * 100m / total, 1);
    }
}
