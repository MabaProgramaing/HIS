using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RecordRetentionCompliance.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RecordRetentionCompliance.Queries.ListEmployeeFileRecordsPastRetention;

/// <summary>Terminated employees (a closed <see cref="OffboardingCase"/>) whose file has passed the
/// configured <see cref="RecordRetentionCategory.EmployeeFile"/> retention period and carry no active
/// <see cref="LegalHold"/> -- the "anonymization-vs-legal-hold" review list spec §52 asks for. Scoped to
/// employee-file records specifically, since that is the one category with a real, unambiguous "record age"
/// concept already in this codebase (the closed offboarding case's own <see cref="OffboardingCase.LastWorkingDate"/>);
/// the other categories have a configurable policy (see <see cref="RecordRetentionPolicy"/>) but no equally
/// clean per-record age to report against yet. Returns nothing when no policy is configured for a given
/// facility/company-wide scope -- silence here means "not yet decided," never "nothing is due."</summary>
public sealed class ListEmployeeFileRecordsPastRetentionQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListEmployeeFileRecordsPastRetentionQuery, Result<IReadOnlyList<RetentionComplianceRecordDto>>>
{
    public async Task<Result<IReadOnlyList<RetentionComplianceRecordDto>>> Handle(
        ListEmployeeFileRecordsPastRetentionQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var closedCases = await dbContext.OffboardingCases.AsNoTracking()
            .Where(c => c.Status == OffboardingCaseStatus.Closed)
            .Select(c => new { c.EmployeeId, c.LastWorkingDate })
            .ToListAsync(cancellationToken);

        if (closedCases.Count == 0)
            return Result.Success<IReadOnlyList<RetentionComplianceRecordDto>>([]);

        var employeeIds = closedCases.Select(c => c.EmployeeId).ToList();

        var latestFacilityByEmployee = (await dbContext.EmploymentAssignments.AsNoTracking()
            .Where(a => employeeIds.Contains(a.EmployeeId))
            .Join(dbContext.Positions.AsNoTracking(), a => a.PositionId, p => p.Id,
                (a, p) => new { a.EmployeeId, a.EffectiveFrom, p.FacilityId })
            .ToListAsync(cancellationToken))
            .GroupBy(x => x.EmployeeId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EffectiveFrom).First().FacilityId);

        var activePolicies = await dbContext.RecordRetentionPolicies.AsNoTracking()
            .Where(p => p.Category == RecordRetentionCategory.EmployeeFile && p.IsActive && p.EffectiveFrom <= today)
            .ToListAsync(cancellationToken);

        var latestPolicyByFacility = activePolicies
            .Where(p => p.FacilityId is not null)
            .GroupBy(p => p.FacilityId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EffectiveFrom).First());

        var companyWidePolicy = activePolicies
            .Where(p => p.FacilityId is null)
            .OrderByDescending(p => p.EffectiveFrom)
            .FirstOrDefault();

        var activeHoldEmployeeIds = (await dbContext.LegalHolds.AsNoTracking()
            .Where(h => employeeIds.Contains(h.EmployeeId) && h.LiftedAt == null)
            .Select(h => h.EmployeeId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var employeeNames = await dbContext.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => new { e.Id, Name = e.Name.FirstName + " " + e.Name.LastName })
            .ToDictionaryAsync(e => e.Id, e => e.Name, cancellationToken);

        var results = new List<RetentionComplianceRecordDto>();

        foreach (var offboarding in closedCases)
        {
            if (activeHoldEmployeeIds.Contains(offboarding.EmployeeId))
                continue;

            RecordRetentionPolicy? policy = null;
            if (latestFacilityByEmployee.TryGetValue(offboarding.EmployeeId, out var facilityId))
                latestPolicyByFacility.TryGetValue(facilityId, out policy);

            policy ??= companyWidePolicy;

            if (policy is null)
                continue;

            var retentionExpiresOn = offboarding.LastWorkingDate.AddYears(policy.RetentionYears);
            if (retentionExpiresOn >= today)
                continue;

            results.Add(new RetentionComplianceRecordDto(
                offboarding.EmployeeId,
                employeeNames.GetValueOrDefault(offboarding.EmployeeId, "?"),
                offboarding.LastWorkingDate,
                policy.RetentionYears,
                retentionExpiresOn));
        }

        return Result.Success<IReadOnlyList<RetentionComplianceRecordDto>>(results.OrderBy(r => r.RetentionExpiresOn).ToList());
    }
}
