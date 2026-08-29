using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.MoveOrgUnit;

public sealed class MoveOrgUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MoveOrgUnitCommand, Result>
{
    public async Task<Result> Handle(MoveOrgUnitCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrgUnit>();

        var orgUnit = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orgUnit is null)
            return Result.Failure(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."));

        if (request.NewParentId == orgUnit.Id)
            return Result.Failure(Error.Validation("OrgUnit.CyclicParent", "An org unit cannot be its own parent."));

        if (request.NewParentId is not null)
        {
            var newParent = await dbContext.OrgUnits.AsNoTracking()
                .Where(u => u.Id == request.NewParentId)
                .Select(u => new { u.Id, u.FacilityId, u.ParentId })
                .FirstOrDefaultAsync(cancellationToken);

            if (newParent is null || newParent.FacilityId != orgUnit.FacilityId)
                return Result.Failure(Error.Validation("OrgUnit.InvalidParent", "The specified parent org unit does not exist in this facility."));

            // Walk up from the proposed parent to the root, rejecting the move if it would create a cycle.
            // Bounded by depth rather than a visited-set: the set would need seeding with orgUnit.Id to
            // catch a direct hit, which then masks that same direct hit as a false "already visited" exit.
            // Checked against the current tree even for a future-dated move -- a compound cycle that would
            // only emerge from several still-pending scheduled moves interacting is a known, accepted edge
            // case (ApplyScheduledOrgUnitMovesJob re-checks at apply time and refuses to corrupt the tree).
            var ancestorId = newParent.ParentId;
            var depth = 0;

            while (ancestorId is not null)
            {
                if (ancestorId == orgUnit.Id)
                    return Result.Failure(Error.Validation("OrgUnit.CyclicParent", "This move would make the org unit an ancestor of itself."));

                if (++depth > 1000)
                    break; // pre-existing corrupt data forming a cycle elsewhere in the tree — not this move's problem to solve

                ancestorId = await dbContext.OrgUnits.AsNoTracking()
                    .Where(u => u.Id == ancestorId)
                    .Select(u => u.ParentId)
                    .FirstOrDefaultAsync(cancellationToken);
            }
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var effectiveDate = request.EffectiveDate ?? today;

        if (effectiveDate <= today)
        {
            orgUnit.Move(request.NewParentId);
            repository.Update(orgUnit);
        }

        // Always recorded, immediate or scheduled -- P1 gap-analysis finding: org-structure effective
        // dating. A future-dated row is a real, queryable "this is what the parent will become" fact from
        // the moment it's requested, even though OrgUnit.ParentId itself doesn't change until
        // ApplyScheduledOrgUnitMovesJob applies it on the day.
        await unitOfWork.Repository<OrgUnitParentHistory>().AddAsync(
            OrgUnitParentHistory.Create(orgUnit.Id, request.NewParentId, effectiveDate), cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
