using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetCredentialingReport;

/// <summary>
/// Credentialing Reports (spec §109). ExpiringCredentials mirrors <c>GetExpiringCredentialsQueryHandler</c>'s
/// exact filter (current-version, Verified/Expiring, ExpiryDate within DaysAhead) rather than dispatching
/// that query through MediatR -- a nested <c>sender.Send</c> would re-run the pipeline's own permission check
/// against <c>hr:credentials:read</c>, which a caller who only holds <c>hr:reports:read</c> may not have (the
/// same reason <c>WorkforcePlanningCalculator</c>/<c>WorkforceCostingCalculator</c> are plain static helpers
/// rather than nested MediatR dispatch). MissingCredentials is scoped to employees holding an Active
/// <see cref="PrivilegeHistory"/> grant whose <see cref="ClinicalPrivilege.RequiredCredentialCategory"/> is
/// set but who have no matching non-expired current-version <see cref="Credential"/> -- this build has no
/// general per-job "required credential" catalog, so a blanket "employee X is missing credential Y" claim
/// for the whole workforce is not attempted; this is the one real "should have but doesn't" relationship the
/// data actually supports. CredentialCompliance is a per-employee rollup of current-version credential
/// status counts (a real credential with Category ProfessionalLicense/BoardCertification/etc.), not a single
/// percentage, since compliance criteria vary by role and this build has no per-role required-credential list
/// to normalize against.
/// </summary>
public sealed class GetCredentialingReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ICurrentUserService currentUser)
    : IRequestHandler<GetCredentialingReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeScope(Guid Id, string Name, string EmployeeNumber, Guid OrgUnitId, string OrgUnitName, Guid FacilityId);

    public async Task<Result<ReportResultDto>> Handle(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        return request.ReportType switch
        {
            CredentialingReportType.ExpiringCredentials => Result.Success(await BuildExpiringCredentialsAsync(request, cancellationToken)),
            CredentialingReportType.ExpiredLicenses => Result.Success(await BuildExpiredLicensesAsync(request, cancellationToken)),
            CredentialingReportType.MissingCredentials => Result.Success(await BuildMissingCredentialsAsync(request, cancellationToken)),
            CredentialingReportType.VerificationStatus => Result.Success(await BuildVerificationStatusAsync(request, cancellationToken)),
            CredentialingReportType.PrivilegeStatus => Result.Success(await BuildPrivilegeStatusAsync(request, cancellationToken)),
            CredentialingReportType.CredentialCompliance => Result.Success(await BuildCredentialComplianceAsync(request, cancellationToken)),
            CredentialingReportType.Fppe => Result.Success(await BuildFppeAsync(request, cancellationToken)),
            CredentialingReportType.Oppe => Result.Success(await BuildOppeAsync(request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported credentialing report type."))
        };
    }

    private async Task<Dictionary<Guid, EmployeeScope>> GetEmployeeScopeAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        // Filtering happens before projecting into EmployeeScope, not after -- EF Core cannot translate a
        // Where predicate that reads a property off a client-side record reconstructed from a prior Select
        // (see GetEmployeeReportQueryHandler's own note on this exact issue). Filtering the raw join aliases
        // instead keeps every predicate on real entity properties, which translates fine.
        var query =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { e, p, u };

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.u.Id == request.OrgUnitId);

        if (request.FacilityId is not null)
            query = query.Where(x => x.p.FacilityId == request.FacilityId);

        return await query
            .Select(x => new EmployeeScope(x.e.Id, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.u.Id, x.u.Name, x.p.FacilityId))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    private async Task<ReportResultDto> BuildExpiringCredentialsAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var credentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.IsCurrentVersion
                && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                && c.ExpiryDate != null && c.ExpiryDate >= today && c.ExpiryDate <= horizon
                && scope.Keys.Contains(c.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("employeeNumber", "Employee Number"), new("orgUnit", "Department"),
            new("category", "Category"), new("credentialNumber", "Credential Number"), new("expiryDate", "Expiry Date")
        };

        var data = credentials.OrderBy(c => c.ExpiryDate).Select(c => Row(columns,
            scope[c.EmployeeId].Name, scope[c.EmployeeId].EmployeeNumber, scope[c.EmployeeId].OrgUnitName,
            c.Category.ToString(), c.CredentialNumber, c.ExpiryDate));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildExpiredLicensesAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var credentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.IsCurrentVersion && c.Status == CredentialVerificationStatus.Expired && scope.Keys.Contains(c.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("employeeNumber", "Employee Number"), new("orgUnit", "Department"),
            new("category", "Category"), new("credentialNumber", "Credential Number"), new("expiryDate", "Expiry Date"),
            new("issuingAuthority", "Issuing Authority")
        };

        var data = credentials.OrderBy(c => c.ExpiryDate).Select(c => Row(columns,
            scope[c.EmployeeId].Name, scope[c.EmployeeId].EmployeeNumber, scope[c.EmployeeId].OrgUnitName,
            c.Category.ToString(), c.CredentialNumber, c.ExpiryDate, c.IssuingAuthority));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildMissingCredentialsAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var activeGrants = await (
            from h in dbContext.PrivilegeHistories.AsNoTracking()
            where h.Status == PrivilegeGrantStatus.Active && scope.Keys.Contains(h.EmployeeId)
            join priv in dbContext.ClinicalPrivileges.AsNoTracking() on h.ClinicalPrivilegeId equals priv.Id
            where priv.RequiredCredentialCategory != null
            select new { h.EmployeeId, PrivilegeName = priv.Name, RequiredCategory = priv.RequiredCredentialCategory!.Value })
            .ToListAsync(cancellationToken);

        var employeeIds = activeGrants.Select(g => g.EmployeeId).Distinct().ToList();

        var nonExpiredCategoriesByEmployee = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.IsCurrentVersion && employeeIds.Contains(c.EmployeeId)
                && c.Status != CredentialVerificationStatus.Expired && c.Status != CredentialVerificationStatus.Revoked)
            .Select(c => new { c.EmployeeId, c.Category })
            .ToListAsync(cancellationToken);

        var heldCategories = nonExpiredCategoriesByEmployee
            .GroupBy(c => c.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Category).ToHashSet());

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("employeeNumber", "Employee Number"), new("orgUnit", "Department"),
            new("privilege", "Privilege Requiring It"), new("missingCategory", "Missing Credential Category")
        };

        var data = activeGrants
            .Where(g => !heldCategories.TryGetValue(g.EmployeeId, out var held) || !held.Contains(g.RequiredCategory))
            .OrderBy(g => scope[g.EmployeeId].Name)
            .Select(g => Row(columns, scope[g.EmployeeId].Name, scope[g.EmployeeId].EmployeeNumber, scope[g.EmployeeId].OrgUnitName,
                g.PrivilegeName, g.RequiredCategory.ToString()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildVerificationStatusAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var credentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.IsCurrentVersion && scope.Keys.Contains(c.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("category", "Category"),
            new("status", "Status"), new("isPrimarySourceVerified", "Primary Source Verified"),
            new("verifiedBy", "Verified By"), new("verificationDate", "Verification Date")
        };

        var data = credentials.OrderBy(c => c.Status).ThenBy(c => scope[c.EmployeeId].Name).Select(c => Row(columns,
            scope[c.EmployeeId].Name, scope[c.EmployeeId].OrgUnitName, c.Category.ToString(), c.Status.ToString(),
            c.IsPrimarySourceVerified, c.VerifiedBy, c.VerificationDate));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildPrivilegeStatusAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var grants = await (
            from h in dbContext.PrivilegeHistories.AsNoTracking()
            where scope.Keys.Contains(h.EmployeeId)
            join priv in dbContext.ClinicalPrivileges.AsNoTracking() on h.ClinicalPrivilegeId equals priv.Id
            select new { h.EmployeeId, PrivilegeName = priv.Name, h.Status, h.EffectiveFrom, h.EffectiveTo, h.Restrictions })
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("privilege", "Privilege"),
            new("status", "Status"), new("effectiveFrom", "Effective From"), new("effectiveTo", "Effective To"),
            new("restrictions", "Restrictions")
        };

        var data = grants.OrderBy(g => scope[g.EmployeeId].Name).Select(g => Row(columns,
            scope[g.EmployeeId].Name, scope[g.EmployeeId].OrgUnitName, g.PrivilegeName, g.Status.ToString(),
            g.EffectiveFrom, g.EffectiveTo, g.Restrictions));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildCredentialComplianceAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var credentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => c.IsCurrentVersion && scope.Keys.Contains(c.EmployeeId))
            .Select(c => new { c.EmployeeId, c.Status })
            .ToListAsync(cancellationToken);

        var byEmployee = credentials.GroupBy(c => c.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("totalCredentials", "Total Credentials"),
            new("verified", "Verified"), new("expiring", "Expiring"), new("expired", "Expired"),
            new("complianceStatus", "Compliance Status")
        };

        var data = byEmployee.Select(kv =>
        {
            var emp = scope[kv.Key];
            var verified = kv.Value.Count(c => c.Status == CredentialVerificationStatus.Verified);
            var expiring = kv.Value.Count(c => c.Status == CredentialVerificationStatus.Expiring);
            var expired = kv.Value.Count(c => c.Status == CredentialVerificationStatus.Expired);
            var status = expired > 0 ? "Non-Compliant" : expiring > 0 ? "At Risk" : "Compliant";

            return Row(columns, emp.Name, emp.OrgUnitName, kv.Value.Count, verified, expiring, expired, status);
        }).OrderBy(r => r["employee"]);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildFppeAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var evaluations = await dbContext.FppeEvaluations.AsNoTracking()
            .Where(f => scope.Keys.Contains(f.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("reason", "Reason"),
            new("periodStart", "Period Start"), new("periodEnd", "Period End"), new("status", "Status"),
            new("casesReviewed", "Cases Reviewed"), new("requiredCases", "Required Cases"), new("finalDecision", "Final Decision")
        };

        // FinalDecision is a peer-review outcome judgment (spec §106), gated behind the report-wide
        // sensitive-data tier -- everything else on this row (dates, case counts, status) is routine
        // compliance tracking, not an evaluative judgment about the employee.
        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = evaluations.OrderByDescending(f => f.PeriodEnd).Select(f => Row(columns,
            scope[f.EmployeeId].Name, scope[f.EmployeeId].OrgUnitName, f.Reason.ToString(), f.PeriodStart, f.PeriodEnd,
            f.Status.ToString(), f.CasesReviewed, f.RequiredCases, showSensitive ? f.FinalDecision.ToString() : ReportResultDto.RedactedPlaceholder));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildOppeAsync(GetCredentialingReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var evaluations = await dbContext.OppeEvaluations.AsNoTracking()
            .Where(o => scope.Keys.Contains(o.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("periodStart", "Period Start"),
            new("periodEnd", "Period End"), new("status", "Status"), new("overallResult", "Overall Result"),
            new("reviewedAt", "Reviewed At")
        };

        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = evaluations.OrderByDescending(o => o.PeriodEnd).Select(o => Row(columns,
            scope[o.EmployeeId].Name, scope[o.EmployeeId].OrgUnitName, o.PeriodStart, o.PeriodEnd, o.Status.ToString(),
            o.OverallResult == null ? null : showSensitive ? o.OverallResult.Value.ToString() : ReportResultDto.RedactedPlaceholder, o.ReviewedAt));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
