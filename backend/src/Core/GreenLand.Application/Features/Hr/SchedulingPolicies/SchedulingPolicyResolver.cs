using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies;

/// <summary>Resolves the rest/consecutive-days rule that actually applies for a given facility and date --
/// a facility-specific active policy wins, then an active company-wide one, then this build's original
/// hardcoded defaults (11 hours / 6 days), preserving today's behavior for any environment with no policy
/// configured at all. Mirrors <c>FinalSettlementCalculator</c>'s own facility-then-company-wide-then-default
/// fallback shape exactly. Shared by <c>RosterConflictDetector</c> and <c>ShiftSwapEligibilityChecker</c> so
/// ordinary roster publishing and a shift swap are always judged against the identical rule, never two
/// independently-drifting copies.</summary>
public static class SchedulingPolicyResolver
{
    public const decimal DefaultMinimumRestHours = 11m;

    public const int DefaultMaxConsecutiveDays = 6;

    public static async Task<(decimal MinimumRestHours, int MaxConsecutiveDays)> ResolveAsync(
        IApplicationDbContext dbContext, Guid? facilityId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var facilityPolicy = facilityId is not null
            ? await dbContext.SchedulingPolicies.AsNoTracking()
                .Where(p => p.FacilityId == facilityId && p.IsActive && p.EffectiveFrom <= asOfDate)
                .OrderByDescending(p => p.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var companyWidePolicy = facilityPolicy is null
            ? await dbContext.SchedulingPolicies.AsNoTracking()
                .Where(p => p.FacilityId == null && p.IsActive && p.EffectiveFrom <= asOfDate)
                .OrderByDescending(p => p.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var minimumRestHours = facilityPolicy?.MinimumRestHours ?? companyWidePolicy?.MinimumRestHours ?? DefaultMinimumRestHours;
        var maxConsecutiveDays = facilityPolicy?.MaxConsecutiveDays ?? companyWidePolicy?.MaxConsecutiveDays ?? DefaultMaxConsecutiveDays;

        return (minimumRestHours, maxConsecutiveDays);
    }
}
