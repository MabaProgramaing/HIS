using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.ReassignRosterEntry;

public sealed class ReassignRosterEntryCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReassignRosterEntryCommand, Result>
{
    public async Task<Result> Handle(ReassignRosterEntryCommand request, CancellationToken cancellationToken)
    {
        var entryRepository = unitOfWork.Repository<RosterEntry>();
        var entry = await entryRepository.GetByIdAsync(request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure(Error.NotFound("RosterEntry.NotFound", $"Roster entry '{request.Id}' was not found."));

        var period = await unitOfWork.Repository<RosterPeriod>().GetByIdAsync(entry.RosterPeriodId, cancellationToken);

        if (period is null || period.Status is RosterPeriodStatus.Locked or RosterPeriodStatus.Closed)
            return Result.Failure(Error.Conflict("RosterPeriod.Locked", "This roster is locked or closed and can no longer be edited."));

        if (request.EmployeeId is not null)
        {
            var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId.Value, cancellationToken) is not null;

            if (!employeeExists)
                return Result.Failure(Error.Validation("RosterEntry.InvalidEmployee", "The specified employee does not exist."));
        }

        var previousEmployeeId = entry.EmployeeId;
        entry.Reassign(request.EmployeeId);
        entryRepository.Update(entry);

        var now = dateTimeProvider.UtcNow;
        await RosterEntryChangeTracker.TrackIfNeededAsync(unitOfWork, period, entry.Id, previousEmployeeId, request.EmployeeId, request.Reason, now, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
