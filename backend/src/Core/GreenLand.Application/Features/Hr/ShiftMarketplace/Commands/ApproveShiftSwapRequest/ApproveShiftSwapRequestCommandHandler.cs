using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Hr.Rostering;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.ApproveShiftSwapRequest;

/// <summary>Approving a marketplace request actually moves the shift(s): for a
/// <see cref="ShiftSwapType.Swap"/> both entries change owners; for <see cref="ShiftSwapType.Offer"/> and
/// <see cref="ShiftSwapType.Pickup"/> only the requester's entry does. Each reassignment goes through
/// <see cref="RosterEntryChangeTracker"/> exactly like a direct manual reassignment would.
/// <see cref="ShiftSwapEligibilityChecker"/> re-runs here too, not just at request creation -- eligibility
/// (a credential, a newly-added conflicting roster entry) can change in the time a request sits pending.</summary>
public sealed class ApproveShiftSwapRequestCommandHandler(
    IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider, IApplicationDbContext dbContext,
    IBusinessRuleEvaluationService businessRuleEvaluationService)
    : IRequestHandler<ApproveShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(ApproveShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ShiftSwapRequest>();
        var swapRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (swapRequest.Status != ShiftSwapStatus.Pending)
            return Result.Failure(Error.Conflict("ShiftSwapRequest.NotPending", "Only a pending request can be approved."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.DecidedByEmployeeId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("ShiftSwapRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.DecidedByEmployeeId == swapRequest.RequesterEmployeeId || request.DecidedByEmployeeId == swapRequest.TargetEmployeeId)
            return Result.Failure(Error.Forbidden("ShiftSwapRequest.CannotApproveOwnRequest", "You cannot approve a shift swap request you are a party to."));

        var entryRepository = unitOfWork.Repository<RosterEntry>();
        var requesterEntry = await entryRepository.GetByIdAsync(swapRequest.RequesterEntryId, cancellationToken);

        if (requesterEntry is null)
            return Result.Failure(Error.Conflict("ShiftSwapRequest.EntryMissing", "The requester's roster entry no longer exists."));

        var period = await unitOfWork.Repository<RosterPeriod>().GetByIdAsync(requesterEntry.RosterPeriodId, cancellationToken);

        if (period is null || period.Status is RosterPeriodStatus.Locked or RosterPeriodStatus.Closed)
            return Result.Failure(Error.Conflict("RosterPeriod.Locked", "This roster is locked or closed and can no longer be edited."));

        var targetEligibility = await ShiftSwapEligibilityChecker.CheckAsync(
            dbContext, businessRuleEvaluationService, dateTimeProvider,
            swapRequest.RequesterEmployeeId, swapRequest.TargetEmployeeId!.Value, requesterEntry.ShiftId, requesterEntry.EntryDate, cancellationToken);

        if (targetEligibility.IsFailure)
            return targetEligibility;

        if (swapRequest.TargetEntryId is not null)
        {
            var targetEntryForEligibility = await entryRepository.GetByIdAsync(swapRequest.TargetEntryId.Value, cancellationToken);

            if (targetEntryForEligibility is not null)
            {
                var requesterEligibility = await ShiftSwapEligibilityChecker.CheckAsync(
                    dbContext, businessRuleEvaluationService, dateTimeProvider,
                    swapRequest.TargetEmployeeId.Value, swapRequest.RequesterEmployeeId,
                    targetEntryForEligibility.ShiftId, targetEntryForEligibility.EntryDate, cancellationToken);

                if (requesterEligibility.IsFailure)
                    return requesterEligibility;
            }
        }

        var now = dateTimeProvider.UtcNow;
        var previousRequesterOwner = requesterEntry.EmployeeId;
        requesterEntry.Reassign(swapRequest.TargetEmployeeId);
        entryRepository.Update(requesterEntry);

        await RosterEntryChangeTracker.TrackIfNeededAsync(
            unitOfWork, period, requesterEntry.Id, previousRequesterOwner, swapRequest.TargetEmployeeId, $"Shift marketplace: {swapRequest.Type}", now, cancellationToken);

        if (swapRequest.TargetEntryId is not null)
        {
            var targetEntry = await entryRepository.GetByIdAsync(swapRequest.TargetEntryId.Value, cancellationToken);

            if (targetEntry is null)
                return Result.Failure(Error.Conflict("ShiftSwapRequest.EntryMissing", "The target's roster entry no longer exists."));

            var previousTargetOwner = targetEntry.EmployeeId;
            targetEntry.Reassign(swapRequest.RequesterEmployeeId);
            entryRepository.Update(targetEntry);

            await RosterEntryChangeTracker.TrackIfNeededAsync(
                unitOfWork, period, targetEntry.Id, previousTargetOwner, swapRequest.RequesterEmployeeId, $"Shift marketplace: {swapRequest.Type}", now, cancellationToken);
        }

        swapRequest.Approve(request.DecidedByEmployeeId, request.Comments, now);
        repository.Update(swapRequest);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
