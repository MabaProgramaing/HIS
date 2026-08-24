using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.SendRosterPeriodBackToDraft;

public sealed class SendRosterPeriodBackToDraftCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SendRosterPeriodBackToDraftCommand, Result>
{
    public async Task<Result> Handle(SendRosterPeriodBackToDraftCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status is not (RosterPeriodStatus.Review or RosterPeriodStatus.Approval))
            return Result.Failure(Error.Conflict("RosterPeriod.CannotSendBack", "Only a roster under review or approval can be sent back to draft."));

        period.SendBackToDraft();
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
