using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies;

/// <summary>Resolves the retention period configured for one record category, mirroring
/// <c>SchedulingPolicyResolver</c>'s facility-then-company-wide fallback shape -- but, unlike that
/// resolver, there is deliberately no third, hardcoded-default fallback: a category with no configured
/// policy returns null (not yet decided), never an invented number of years.</summary>
public static class RecordRetentionPolicyResolver
{
    public static async Task<int?> ResolveRetentionYearsAsync(
        IApplicationDbContext dbContext, RecordRetentionCategory category, Guid? facilityId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        if (facilityId is not null)
        {
            var facilityPolicy = await dbContext.RecordRetentionPolicies.AsNoTracking()
                .Where(p => p.Category == category && p.FacilityId == facilityId && p.IsActive && p.EffectiveFrom <= asOfDate)
                .OrderByDescending(p => p.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (facilityPolicy is not null)
                return facilityPolicy.RetentionYears;
        }

        var companyWidePolicy = await dbContext.RecordRetentionPolicies.AsNoTracking()
            .Where(p => p.Category == category && p.FacilityId == null && p.IsActive && p.EffectiveFrom <= asOfDate)
            .OrderByDescending(p => p.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        return companyWidePolicy?.RetentionYears;
    }
}
