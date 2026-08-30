using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;

public sealed class CreateShiftSwapRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateShiftSwapRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var requesterEntry = await unitOfWork.Repository<RosterEntry>().GetByIdAsync(request.RequesterEntryId, cancellationToken);

        if (requesterEntry is null)
            return Result.Failure<Guid>(Error.Validation("ShiftSwapRequest.InvalidRequesterEntry", "The specified requester roster entry does not exist."));

        if (request.Type == ShiftSwapType.Pickup)
        {
            if (requesterEntry.EmployeeId is not null)
                return Result.Failure<Guid>(Error.Conflict("ShiftSwapRequest.EntryNotOpen", "A pickup request can only target an unassigned roster entry."));
        }
        else if (requesterEntry.EmployeeId != request.RequesterEmployeeId)
        {
            return Result.Failure<Guid>(Error.Validation("ShiftSwapRequest.NotOwner", "The requester does not own the specified roster entry."));
        }

        var targetEmployeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.TargetEmployeeId, cancellationToken) is not null;

        if (!targetEmployeeExists)
            return Result.Failure<Guid>(Error.Validation("ShiftSwapRequest.InvalidTargetEmployee", "The specified target employee does not exist."));

        RosterEntry? targetEntry = null;

        if (request.Type == ShiftSwapType.Swap)
        {
            targetEntry = await unitOfWork.Repository<RosterEntry>().GetByIdAsync(request.TargetEntryId!.Value, cancellationToken);

            if (targetEntry is null || targetEntry.EmployeeId != request.TargetEmployeeId)
                return Result.Failure<Guid>(Error.Validation("ShiftSwapRequest.InvalidTargetEntry", "The target does not own the specified roster entry."));
        }

        var targetAlreadyBooked = await dbContext.RosterEntries.AsNoTracking()
            .AnyAsync(e => e.EmployeeId == request.TargetEmployeeId && e.EntryDate == requesterEntry.EntryDate && e.Id != request.TargetEntryId, cancellationToken);

        if (targetAlreadyBooked)
            return Result.Failure<Guid>(Error.Conflict("ShiftSwapRequest.TargetDoubleBooked", "The target employee already has a shift scheduled on that date."));

        if (targetEntry is not null)
        {
            var requesterAlreadyBooked = await dbContext.RosterEntries.AsNoTracking()
                .AnyAsync(e => e.EmployeeId == request.RequesterEmployeeId && e.EntryDate == targetEntry.EntryDate && e.Id != request.RequesterEntryId, cancellationToken);

            if (requesterAlreadyBooked)
                return Result.Failure<Guid>(Error.Conflict("ShiftSwapRequest.RequesterDoubleBooked", "The requester already has a shift scheduled on the target's date."));
        }

        // Qualification/rest validation (spec §42) the entity's own class doc comment promises happens here
        // -- the target must actually be eligible to take over the requester's shift; for a Swap, the
        // requester must equally be eligible to take over the target's shift, since both sides change hands.
        var targetEligibility = await ShiftSwapEligibilityChecker.CheckAsync(
            dbContext, businessRuleEvaluationService, dateTimeProvider,
            request.RequesterEmployeeId, request.TargetEmployeeId, requesterEntry.ShiftId, requesterEntry.EntryDate, cancellationToken);

        if (targetEligibility.IsFailure)
            return Result.Failure<Guid>(targetEligibility.FirstError);

        if (targetEntry is not null)
        {
            var requesterEligibility = await ShiftSwapEligibilityChecker.CheckAsync(
                dbContext, businessRuleEvaluationService, dateTimeProvider,
                request.TargetEmployeeId, request.RequesterEmployeeId, targetEntry.ShiftId, targetEntry.EntryDate, cancellationToken);

            if (requesterEligibility.IsFailure)
                return Result.Failure<Guid>(requesterEligibility.FirstError);
        }

        var swapRequest = ShiftSwapRequest.Create(
            request.Type, request.RequesterEmployeeId, request.RequesterEntryId, request.TargetEmployeeId, request.TargetEntryId, request.Reason);

        await unitOfWork.Repository<ShiftSwapRequest>().AddAsync(swapRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(swapRequest.Id);
    }
}
