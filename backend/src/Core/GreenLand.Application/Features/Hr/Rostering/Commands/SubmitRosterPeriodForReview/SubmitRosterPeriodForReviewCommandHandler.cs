using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.SubmitRosterPeriodForReview;

public sealed class SubmitRosterPeriodForReviewCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SubmitRosterPeriodForReviewCommand, Result>
{
    public async Task<Result> Handle(SubmitRosterPeriodForReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RosterPeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("RosterPeriod.NotFound", $"Roster period '{request.Id}' was not found."));

        if (period.Status != RosterPeriodStatus.Draft)
            return Result.Failure(Error.Conflict("RosterPeriod.CannotSubmitForReview", "Only a draft roster can be submitted for review."));

        period.SubmitForReview();
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
