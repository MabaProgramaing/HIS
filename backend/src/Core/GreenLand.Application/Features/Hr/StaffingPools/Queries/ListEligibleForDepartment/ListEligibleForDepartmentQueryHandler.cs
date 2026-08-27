using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.ListEligibleForDepartment;

/// <summary>
/// Reuses two existing requirement sources rather than inventing a parallel eligibility engine: mandatory
/// <see cref="PositionCompetency"/> rows for the department's active <see cref="Position"/>s (the exact same
/// "does this employee qualify" data <c>RosterConflictDetector</c>'s Expired Competency check reads), and
/// <see cref="GetJobCredentialRequirementsQueryHandler"/> (Business Rule Engine, spec §101) for the
/// credential categories those positions' <see cref="Job"/>s require -- the same source
/// <c>GetEmployeeCredentialComplianceQueryHandler</c> already reuses for a single employee's own job. A member
/// is eligible only when every mandatory competency is held at <see cref="CompetencyAssessmentResult.Competent"/>
/// (unexpired) and every required credential category has a currently valid <see cref="Credential"/>, mirroring
/// <c>RosterConflictDetector</c>'s ExpiredCompetency/InvalidCredential checks and
/// <c>GetEmployeeCredentialComplianceQueryHandler</c>'s compliance logic respectively.
/// </summary>
public sealed class ListEligibleForDepartmentQueryHandler(
    IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListEligibleForDepartmentQuery, Result<StaffingPoolEligibilityResultDto>>
{
    public async Task<Result<StaffingPoolEligibilityResultDto>> Handle(ListEligibleForDepartmentQuery request, CancellationToken cancellationToken)
    {
        var pool = await dbContext.StaffingPools.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.StaffingPoolId, cancellationToken);

        if (pool is null)
            return Result.Failure<StaffingPoolEligibilityResultDto>(Error.NotFound("StaffingPool.NotFound", $"Staffing pool '{request.StaffingPoolId}' was not found."));

        var orgUnit = await dbContext.OrgUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.OrgUnitId, cancellationToken);

        if (orgUnit is null)
            return Result.Failure<StaffingPoolEligibilityResultDto>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        var isEligibleDepartment = await dbContext.StaffingPoolEligibleDepartments.AsNoTracking()
            .AnyAsync(d => d.StaffingPoolId == request.StaffingPoolId && d.OrgUnitId == request.OrgUnitId, cancellationToken);

        if (!isEligibleDepartment)
        {
            return Result.Failure<StaffingPoolEligibilityResultDto>(Error.Validation(
                "StaffingPool.NotEligibleDepartment", $"'{orgUnit.Name}' is not configured as an eligible department for this staffing pool."));
        }

        var departmentPositions = await dbContext.Positions.AsNoTracking()
            .Where(p => p.OrgUnitId == request.OrgUnitId && p.IsActive)
            .Select(p => new { p.Id, p.JobId })
            .ToListAsync(cancellationToken);

        var positionIds = departmentPositions.Select(p => p.Id).ToList();

        var requiredCompetencyIds = await dbContext.PositionCompetencies.AsNoTracking()
            .Where(pc => positionIds.Contains(pc.PositionId) && pc.IsMandatory)
            .Select(pc => pc.CompetencyId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var competencyNames = await dbContext.Competencies.AsNoTracking()
            .Where(c => requiredCompetencyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var jobRequirementHandler = new GetJobCredentialRequirementsQueryHandler(dbContext, businessRuleEvaluationService, dateTimeProvider);
        var requiredCredentialCategories = new HashSet<CredentialCategory>();

        foreach (var jobId in departmentPositions.Select(p => p.JobId).Distinct())
        {
            var requirementsResult = await jobRequirementHandler.Handle(new GetJobCredentialRequirementsQuery(jobId), cancellationToken);

            if (requirementsResult.IsFailure)
                continue;

            foreach (var requirement in requirementsResult.Value)
            {
                if (Enum.TryParse<CredentialCategory>(requirement.CredentialCategory, ignoreCase: true, out var category))
                    requiredCredentialCategories.Add(category);
            }
        }

        var members = await dbContext.StaffingPoolMembers.AsNoTracking()
            .Where(m => m.StaffingPoolId == request.StaffingPoolId && m.IsActive)
            .ToListAsync(cancellationToken);

        var employeeIds = members.Select(m => m.EmployeeId).ToList();

        var employeeNames = await dbContext.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var employeeCompetencies = await dbContext.EmployeeCompetencies.AsNoTracking()
            .Where(ec => employeeIds.Contains(ec.EmployeeId) && requiredCompetencyIds.Contains(ec.CompetencyId))
            .ToListAsync(cancellationToken);

        var employeeCredentials = await dbContext.Credentials.AsNoTracking()
            .Where(c => employeeIds.Contains(c.EmployeeId) && c.IsCurrentVersion)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);
        var memberResults = new List<StaffingPoolEligibilityMemberDto>();

        foreach (var member in members)
        {
            var gaps = new List<string>();

            foreach (var competencyId in requiredCompetencyIds)
            {
                var competencyName = competencyNames.GetValueOrDefault(competencyId, competencyId.ToString());

                var status = employeeCompetencies.FirstOrDefault(ec => ec.EmployeeId == member.EmployeeId && ec.CompetencyId == competencyId);

                var isSatisfied = status is { Status: CompetencyAssessmentResult.Competent }
                    && (status.ExpiryDate is null || status.ExpiryDate >= today);

                if (!isSatisfied)
                    gaps.Add($"Missing or expired competency: {competencyName}");
            }

            foreach (var category in requiredCredentialCategories)
            {
                var hasValidCredential = employeeCredentials.Any(c =>
                    c.EmployeeId == member.EmployeeId && c.Category == category
                    && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                    && (c.ExpiryDate is null || c.ExpiryDate >= today));

                if (!hasValidCredential)
                    gaps.Add($"Missing or expired credential: {category}");
            }

            var employeeName = employeeNames.GetValueOrDefault(member.EmployeeId, member.EmployeeId.ToString());

            memberResults.Add(new StaffingPoolEligibilityMemberDto(member.EmployeeId, employeeName, gaps.Count == 0, gaps));
        }

        return Result.Success(new StaffingPoolEligibilityResultDto(request.StaffingPoolId, request.OrgUnitId, orgUnit.Name, memberResults));
    }
}
