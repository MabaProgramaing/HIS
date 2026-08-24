using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.RemoveRosterEntry;

public sealed class RemoveRosterEntryCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RemoveRosterEntryCommand, Result>
{
    public async Task<Result> Handle(RemoveRosterEntryCommand request, CancellationToken cancellationToken)
    {
        var entryRepository = unitOfWork.Repository<RosterEntry>();
        var entry = await entryRepository.GetByIdAsync(request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure(Error.NotFound("RosterEntry.NotFound", $"Roster entry '{request.Id}' was not found."));

        var period = await unitOfWork.Repository<RosterPeriod>().GetByIdAsync(entry.RosterPeriodId, cancellationToken);

        if (period is null || period.Status is RosterPeriodStatus.Locked or RosterPeriodStatus.Closed)
            return Result.Failure(Error.Conflict("RosterPeriod.Locked", "This roster is locked or closed and can no longer be edited."));

        var now = dateTimeProvider.UtcNow;
        await RosterEntryChangeTracker.TrackIfNeededAsync(unitOfWork, period, entry.Id, entry.EmployeeId, null, request.Reason, now, cancellationToken);

        await entryRepository.SoftDeleteAsync(entry.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
