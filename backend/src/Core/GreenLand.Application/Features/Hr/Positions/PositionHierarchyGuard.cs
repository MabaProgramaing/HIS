using System.Linq.Expressions;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Positions;

/// <summary>P1 gap-analysis finding: <see cref="OrgUnit"/> already refuses a move that would make it its
/// own ancestor (<c>MoveOrgUnitCommandHandler</c>), but <see cref="Position.ReportingPositionId"/> and
/// <see cref="Position.FunctionalManagerPositionId"/> had no equivalent check at all -- only a single-hop
/// self-check (<see cref="Position.Update"/> refuses only a position reporting directly to itself, not
/// A→B→A). Mirrors <c>MoveOrgUnitCommandHandler</c>'s own ancestor-walk exactly, called once per field
/// since a direct-line cycle and a functional-line cycle are unrelated conditions -- Position deliberately
/// has two independent self-referencing chains, not one shared hierarchy.</summary>
public static class PositionHierarchyGuard
{
    public static async Task<bool> WouldCreateCycleAsync(
        IApplicationDbContext dbContext, Guid positionId, Guid proposedParentId, Expression<Func<Position, Guid?>> parentSelector, CancellationToken cancellationToken)
    {
        if (proposedParentId == positionId)
            return true;

        var ancestorId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == proposedParentId)
            .Select(parentSelector)
            .FirstOrDefaultAsync(cancellationToken);

        var depth = 0;

        while (ancestorId is not null)
        {
            if (ancestorId == positionId)
                return true;

            if (++depth > 1000)
                break; // pre-existing corrupt data forming a cycle elsewhere in the chain — not this change's problem to solve

            ancestorId = await dbContext.Positions.AsNoTracking()
                .Where(p => p.Id == ancestorId)
                .Select(parentSelector)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return false;
    }
}
