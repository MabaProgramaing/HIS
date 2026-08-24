using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.LockRosterPeriod;

public sealed class LockRosterPeriodCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider) : IRequestHandler<LockRosterPeriodCommand, Result>
{
    public async Task<Result> Handle(LockRosterPeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status is not (RosterPeriodStatus.Published or RosterPeriodStatus.Modified))
            return Result.Failure(Error.Conflict("RosterPeriod.CannotLock", "Only a published roster can be locked."));

        period.Lock(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
