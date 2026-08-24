using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeavePolicies;

/// <summary>Picks the single <see cref="LeavePolicy"/> that governs one employee's leave for one
/// <see cref="LeaveType"/>, following <see cref="OnboardingTemplate"/>'s exact "all scope fields null =
/// applies to everyone, most-specific-match wins" convention: every non-null scope field on a candidate
/// policy must agree with the employee, and among agreeing candidates the one with the most non-null
/// fields set wins (ties broken by whichever the query returns first -- deliberately not defined further,
/// matching this codebase's existing tie-break precedent).</summary>
public static class LeavePolicyMatcher
{
    public static async Task<LeavePolicy?> MatchAsync(
        IApplicationDbContext dbContext,
        Guid leaveTypeId,
        Guid? facilityId,
        EmployeeType employeeType,
        Gender gender,
        int? jobGradeLevel,
        CancellationToken cancellationToken)
    {
        var candidates = await dbContext.LeavePolicies.AsNoTracking()
            .Where(p => p.IsActive && p.LeaveTypeId == leaveTypeId)
            .Where(p => p.FacilityId == null || p.FacilityId == facilityId)
            .Where(p => p.EmployeeType == null || p.EmployeeType == employeeType)
            .Where(p => p.Gender == null || p.Gender == gender)
            .Where(p => p.MinJobGradeLevel == null || (jobGradeLevel != null && jobGradeLevel >= p.MinJobGradeLevel))
            .ToListAsync(cancellationToken);

        return candidates
            .OrderByDescending(p =>
                (p.FacilityId != null ? 1 : 0) + (p.EmployeeType != null ? 1 : 0) +
                (p.Gender != null ? 1 : 0) + (p.MinJobGradeLevel != null ? 1 : 0))
            .FirstOrDefault();
    }
}
