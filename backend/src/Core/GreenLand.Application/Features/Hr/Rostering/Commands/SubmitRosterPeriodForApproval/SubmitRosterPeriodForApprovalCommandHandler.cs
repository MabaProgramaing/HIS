using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.SubmitRosterPeriodForApproval;

public sealed class SubmitRosterPeriodForApprovalCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SubmitRosterPeriodForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitRosterPeriodForApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status != RosterPeriodStatus.Review)
            return Result.Failure(Error.Conflict("RosterPeriod.CannotSubmitForApproval", "Only a roster under review can be submitted for approval."));

        period.SubmitForApproval();
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
