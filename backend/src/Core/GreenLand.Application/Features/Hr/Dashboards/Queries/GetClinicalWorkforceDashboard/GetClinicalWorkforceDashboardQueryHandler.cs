using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Application.Features.Hr.WorkloadAssessments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetClinicalWorkforceDashboard;

/// <summary>
/// Clinical Workforce Dashboard (spec §117). Staff-by-Facility/OrgUnit come from real filled
/// <see cref="Position"/> rows. Coverage reuses <see cref="StaffingCoverageCalculator"/> -- the "current vs
/// required across every currently-assessed org unit" computation spec §117 wants. Skill Mix uses Job as the
/// closest tracked skill proxy (this build's established convention, see
/// <c>GetWorkforceReportQueryHandler</c>'s own SkillGaps doc comment). Credential/Training Compliance reuse
/// <see cref="DashboardMetrics"/>. Nurse/Physician Coverage read the Coverage rows whose Job name contains
/// "Nurse"/"Physician" -- there is no structural clinical-role field on <see cref="Job"/> to key off, so a
/// case-insensitive name match is used, the same "no structural field, match by name text" precedent
/// <c>GetPayrollReportQueryHandler</c> already established for Tax/Social Security lines. Overtime Risk
/// reuses the exact same stored <see cref="RosterConflictType.MaxConsecutiveShiftViolation"/> findings
/// <c>GetRosterReportQueryHandler</c>'s own OvertimeRisk report type reads. Privilege Compliance is the
/// completion rate of the privileging governance queue (Approved out of every non-Draft
/// <see cref="PrivilegeRequest"/>) -- not a strict per-employee "every required privilege granted" figure,
/// since no privilege-to-job scoping exists in this build to compute that honestly.
/// </summary>
public sealed class GetClinicalWorkforceDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetClinicalWorkforceDashboardQuery, Result<ClinicalWorkforceDashboardDto>>
{
    private const int LicenseExpiryDaysAhead = 90;

    public async Task<Result<ClinicalWorkforceDashboardDto>> Handle(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var filledPositions = await GetFilledPositionsAsync(request, cancellationToken);

        var staffByFacility = filledPositions
            .GroupBy(p => (p.FacilityId, p.FacilityName))
            .Select(g => new ClinicalStaffingByFacilityRowDto(g.Key.FacilityId, g.Key.FacilityName, g.Count(), g.Sum(p => p.Fte)))
            .OrderBy(r => r.FacilityName)
            .ToList();

        var staffByOrgUnit = filledPositions
            .GroupBy(p => (p.OrgUnitId, p.OrgUnitName, p.OrgUnitType, p.FacilityId, p.FacilityName))
            .Select(g => new ClinicalStaffingByOrgUnitRowDto(g.Key.OrgUnitId, g.Key.OrgUnitName, g.Key.OrgUnitType, g.Key.FacilityId, g.Key.FacilityName, g.Count(), g.Sum(p => p.Fte)))
            .OrderBy(r => r.OrgUnitName)
            .ToList();

        var totalStaff = filledPositions.Count;

        var skillMix = filledPositions
            .GroupBy(p => (p.JobId, p.JobName))
            .Select(g => new SkillMixRowDto(g.Key.JobId, g.Key.JobName, g.Count(), totalStaff == 0 ? 0 : Math.Round(g.Count() * 100m / totalStaff, 1)))
            .OrderByDescending(r => r.CurrentHeadcount)
            .ToList();

        var coverage = await StaffingCoverageCalculator.ComputeAsync(dbContext, request.FacilityId, null, cancellationToken);

        var nurseCoverage = SummarizeCoverage(coverage, "Nurse");
        var physicianCoverage = SummarizeCoverage(coverage, "Physician");

        var credentials = await DashboardMetrics.ComputeCredentialComplianceAsync(dbContext, request.FacilityId, cancellationToken);
        var training = await DashboardMetrics.ComputeTrainingComplianceAsync(dbContext, dateTimeProvider, null, request.FacilityId, cancellationToken);

        var licenseExpirations = await ComputeLicenseExpirationsAsync(request, cancellationToken);
        var privilegeCompliance = await ComputePrivilegeComplianceAsync(request, cancellationToken);
        var onCallAssignmentCount = await ComputeOnCallAssignmentCountAsync(request, cancellationToken);
        var overtimeRiskFindingCount = await ComputeOvertimeRiskFindingCountAsync(request, cancellationToken);

        return Result.Success(new ClinicalWorkforceDashboardDto(
            request.PeriodStart, request.PeriodEnd, staffByFacility, staffByOrgUnit, coverage, skillMix,
            credentials.CompliancePercent, licenseExpirations, privilegeCompliance, training.CompliancePercent,
            nurseCoverage, physicianCoverage, onCallAssignmentCount, overtimeRiskFindingCount));
    }

    private sealed record FilledPositionRow(
        Guid OrgUnitId, string OrgUnitName, string OrgUnitType, Guid FacilityId, string FacilityName, Guid JobId, string JobName, decimal Fte);

    private async Task<List<FilledPositionRow>> GetFilledPositionsAsync(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var query =
            from p in dbContext.Positions.AsNoTracking()
            where p.Status == PositionStatus.Filled
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            select new FilledPositionRow(u.Id, u.Name, u.Type.ToString(), f.Id, f.Name, j.Id, j.Name, p.Fte);

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        return await query.ToListAsync(cancellationToken);
    }

    private static ClinicalCoverageSummaryDto? SummarizeCoverage(List<StaffingCoverageRowDto> coverage, string jobNameContains)
    {
        var matching = coverage.Where(r => r.JobName.Contains(jobNameContains, StringComparison.OrdinalIgnoreCase)).ToList();

        if (matching.Count == 0)
            return null;

        var current = matching.Sum(r => r.CurrentHeadcount);
        var required = matching.Sum(r => r.RequiredHeadcount);
        return new ClinicalCoverageSummaryDto(current, required, required - current);
    }

    private async Task<int> ComputeLicenseExpirationsAsync(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(LicenseExpiryDaysAhead);

        var query =
            from c in dbContext.Credentials.AsNoTracking()
            where c.IsCurrentVersion && c.Category == CredentialCategory.ProfessionalLicense
                && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                && c.ExpiryDate != null && c.ExpiryDate >= today && c.ExpiryDate <= horizon
            select c;

        if (request.FacilityId is not null)
        {
            query =
                from c in query
                join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
                join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
                where p.FacilityId == request.FacilityId
                select c;
        }

        return await query.CountAsync(cancellationToken);
    }

    private async Task<decimal?> ComputePrivilegeComplianceAsync(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var query =
            from r in dbContext.PrivilegeRequests.AsNoTracking()
            where r.Status != PrivilegeRequestStatus.Draft
            select r;

        if (request.FacilityId is not null)
        {
            query =
                from r in query
                join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
                join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
                where p.FacilityId == request.FacilityId
                select r;
        }

        var statuses = await query.Select(r => r.Status).ToListAsync(cancellationToken);

        if (statuses.Count == 0)
            return null;

        var approved = statuses.Count(s => s == PrivilegeRequestStatus.Approved);
        return Math.Round(approved * 100m / statuses.Count, 1);
    }

    private async Task<int> ComputeOnCallAssignmentCountAsync(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var periodStartInstant = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var periodEndInstant = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var query =
            from a in dbContext.OnCallAssignments.AsNoTracking()
            where a.ScheduledStart <= periodEndInstant && a.ScheduledEnd >= periodStartInstant
            select a;

        if (request.FacilityId is not null)
        {
            query =
                from a in query
                join u in dbContext.OrgUnits.AsNoTracking() on a.OrgUnitId equals u.Id
                where u.FacilityId == request.FacilityId
                select a;
        }

        return await query.CountAsync(cancellationToken);
    }

    private async Task<int> ComputeOvertimeRiskFindingCountAsync(GetClinicalWorkforceDashboardQuery request, CancellationToken cancellationToken)
    {
        var periodsQuery = dbContext.RosterPeriods.AsNoTracking()
            .Where(p => p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart);

        if (request.FacilityId is not null)
        {
            periodsQuery =
                from p in periodsQuery
                join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
                where u.FacilityId == request.FacilityId
                select p;
        }

        var periodIds = await periodsQuery.Select(p => p.Id).ToListAsync(cancellationToken);

        return await dbContext.RosterConflicts.AsNoTracking()
            .CountAsync(c => periodIds.Contains(c.RosterPeriodId) && c.Type == RosterConflictType.MaxConsecutiveShiftViolation, cancellationToken);
    }
}
