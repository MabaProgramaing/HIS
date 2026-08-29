using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.OrgUnits.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) completing the P1 gap-analysis
/// "no org-structure-level effective dating" finding's future-dating half: applies any
/// <see cref="OrgUnitParentHistory"/> row whose effective date has arrived but whose parent
/// <see cref="OrgUnit.ParentId"/> doesn't reflect yet -- i.e. a move scheduled via <c>MoveOrgUnitCommand</c>'s
/// <c>EffectiveDate</c>. Idempotent by construction (re-resolving "the parent as of today" and comparing
/// against the live field), so a missed day or a re-run never double-applies anything.</summary>
public sealed class ApplyScheduledOrgUnitMovesJob(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<ApplyScheduledOrgUnitMovesJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var candidateOrgUnitIds = await dbContext.OrgUnitParentHistories.AsNoTracking()
                .Where(h => h.EffectiveFrom <= today)
                .Select(h => h.OrgUnitId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var applied = 0;
            var blocked = 0;

            foreach (var orgUnitId in candidateOrgUnitIds)
            {
                var orgUnit = await dbContext.OrgUnits.FirstOrDefaultAsync(u => u.Id == orgUnitId, cancellationToken);

                if (orgUnit is null)
                    continue;

                var resolvedParentId = await OrgUnitParentResolver.ResolveParentIdAsync(dbContext, orgUnitId, today, cancellationToken);

                if (resolvedParentId == orgUnit.ParentId)
                    continue; // already applied, or nothing to do

                // Re-checked at apply time -- a compound cycle that only emerges from several still-pending
                // scheduled moves interacting is possible, even though each move was cycle-safe against the
                // tree at the moment it was individually scheduled.
                if (resolvedParentId is not null && await WouldCreateCycleAsync(dbContext, orgUnitId, resolvedParentId.Value, cancellationToken))
                {
                    logger.LogError("ApplyScheduledOrgUnitMovesJob: refusing to apply a scheduled move for org unit {OrgUnitId} that would create a cycle.", orgUnitId);
                    blocked++;
                    continue;
                }

                orgUnit.Move(resolvedParentId);
                applied++;
            }

            if (applied > 0)
                await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "ApplyScheduledOrgUnitMovesJob applied {Applied} scheduled org unit move(s); {Blocked} blocked by a would-be cycle.", applied, blocked);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ApplyScheduledOrgUnitMovesJob failed.");
        }
    }

    private static async Task<bool> WouldCreateCycleAsync(IApplicationDbContext dbContext, Guid orgUnitId, Guid proposedParentId, CancellationToken cancellationToken)
    {
        Guid? ancestorId = proposedParentId;
        var depth = 0;

        while (ancestorId is not null)
        {
            if (ancestorId == orgUnitId)
                return true;

            if (++depth > 1000)
                break;

            ancestorId = await dbContext.OrgUnits.AsNoTracking()
                .Where(u => u.Id == ancestorId)
                .Select(u => u.ParentId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return false;
    }
}
