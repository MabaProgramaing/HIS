using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CloseRosterPeriod;

public sealed class CloseRosterPeriodCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider) : IRequestHandler<CloseRosterPeriodCommand, Result>
{
    public async Task<Result> Handle(CloseRosterPeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status != RosterPeriodStatus.Locked)
            return Result.Failure(Error.Conflict("RosterPeriod.CannotClose", "Only a locked roster can be closed."));

        period.Close(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
