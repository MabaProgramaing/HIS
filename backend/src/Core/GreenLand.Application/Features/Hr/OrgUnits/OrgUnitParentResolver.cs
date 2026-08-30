using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits;

/// <summary>Resolves an <see cref="OrgUnit"/>'s parent as of a given date from
/// <see cref="OrgUnitParentHistory"/> -- the latest row whose <see cref="OrgUnitParentHistory.EffectiveFrom"/>
/// has arrived by that date, mirroring <c>LeavePolicyMatcher</c>'s own "latest effective version" resolution.
/// Shared by <c>MoveOrgUnitCommandHandler</c> (to compute the current answer before recording a new one) and
/// <c>ApplyScheduledOrgUnitMovesJob</c> (to detect a future-dated row whose date has now arrived).</summary>
public static class OrgUnitParentResolver
{
    /// <returns>The parent as of <paramref name="asOfDate"/>, or <see langword="null"/> both when the
    /// resolved parent is the root and when no history row exists yet for this unit at all (a unit created
    /// before this feature existed, not yet backfilled) -- callers that need to tell those apart should
    /// check <see cref="HasAnyHistoryAsync"/> first.</returns>
    public static async Task<Guid?> ResolveParentIdAsync(IApplicationDbContext dbContext, Guid orgUnitId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var latest = await dbContext.OrgUnitParentHistories.AsNoTracking()
            .Where(h => h.OrgUnitId == orgUnitId && h.EffectiveFrom <= asOfDate)
            .OrderByDescending(h => h.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        return latest?.ParentId;
    }

    public static Task<bool> HasAnyHistoryAsync(IApplicationDbContext dbContext, Guid orgUnitId, CancellationToken cancellationToken) =>
        dbContext.OrgUnitParentHistories.AsNoTracking().AnyAsync(h => h.OrgUnitId == orgUnitId, cancellationToken);
}
