using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.AddRosterEntry;

public sealed class AddRosterEntryCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddRosterEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddRosterEntryCommand request, CancellationToken cancellationToken)
    {
        var period = await unitOfWork.Repository<RosterPeriod>().GetByIdAsync(request.RosterPeriodId, cancellationToken);

        if (period is null)
            return Result.Failure<Guid>(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.RosterPeriodId}' was not found."));

        if (period.Status is RosterPeriodStatus.Locked or RosterPeriodStatus.Closed)
            return Result.Failure<Guid>(Error.Conflict("RosterPeriod.Locked", "This roster is locked or closed and can no longer be edited."));

        if (request.EntryDate < period.PeriodStart || request.EntryDate > period.PeriodEnd)
            return Result.Failure<Guid>(Error.Validation("RosterEntry.OutsidePeriod", "The entry date must fall within the roster period."));

        var shiftExists = await unitOfWork.Repository<Shift>().GetByIdAsync(request.ShiftId, cancellationToken) is not null;

        if (!shiftExists)
            return Result.Failure<Guid>(Error.Validation("RosterEntry.InvalidShift", "The specified shift does not exist."));

        if (request.EmployeeId is not null)
        {
            var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId.Value, cancellationToken) is not null;

            if (!employeeExists)
                return Result.Failure<Guid>(Error.Validation("RosterEntry.InvalidEmployee", "The specified employee does not exist."));
        }

        var entry = RosterEntry.Create(request.RosterPeriodId, request.EmployeeId, request.ShiftId, request.EntryDate, request.Notes);

        await unitOfWork.Repository<RosterEntry>().AddAsync(entry, cancellationToken);

        var now = dateTimeProvider.UtcNow;
        await RosterEntryChangeTracker.TrackIfNeededAsync(unitOfWork, period, entry.Id, null, request.EmployeeId, "Entry added after publish", now, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
