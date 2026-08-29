using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeavePolicies;

/// <summary>Picks the single <see cref="LeavePolicy"/> that governs one employee's leave for one
/// <see cref="LeaveType"/> as of <paramref name="asOfDate"/> (P1 gap-analysis finding: policy versioning
/// -- see <see cref="LeavePolicy"/>'s own doc comment), following <see cref="OnboardingTemplate"/>'s exact
/// "all scope fields null = applies to everyone, most-specific-match wins" convention: every non-null scope
/// field on a candidate policy must agree with the employee, and among agreeing candidates whose
/// <see cref="LeavePolicy.EffectiveFrom"/> has already arrived by <paramref name="asOfDate"/>, the one with
/// the most non-null scope fields set wins; among ties on specificity, the most recently effective version
/// wins (so a revision only ever changes matching for dates on or after its own effective date, never for
/// a date the caller is asking about that predates it).</summary>
public static class LeavePolicyMatcher
{
    public static async Task<LeavePolicy?> MatchAsync(
        IApplicationDbContext dbContext,
        Guid leaveTypeId,
        Guid? facilityId,
        EmployeeType employeeType,
        Gender gender,
        int? jobGradeLevel,
        DateOnly asOfDate,
        CancellationToken cancellationToken)
    {
        var candidates = await dbContext.LeavePolicies.AsNoTracking()
            .Where(p => p.IsActive && p.LeaveTypeId == leaveTypeId && p.EffectiveFrom <= asOfDate)
            .Where(p => p.FacilityId == null || p.FacilityId == facilityId)
            .Where(p => p.EmployeeType == null || p.EmployeeType == employeeType)
            .Where(p => p.Gender == null || p.Gender == gender)
            .Where(p => p.MinJobGradeLevel == null || (jobGradeLevel != null && jobGradeLevel >= p.MinJobGradeLevel))
            .ToListAsync(cancellationToken);

        return candidates
            .OrderByDescending(p =>
                (p.FacilityId != null ? 1 : 0) + (p.EmployeeType != null ? 1 : 0) +
                (p.Gender != null ? 1 : 0) + (p.MinJobGradeLevel != null ? 1 : 0))
            .ThenByDescending(p => p.EffectiveFrom)
            .FirstOrDefault();
    }
}
