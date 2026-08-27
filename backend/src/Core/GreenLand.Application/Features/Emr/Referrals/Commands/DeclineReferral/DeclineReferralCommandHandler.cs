using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.DeclineReferral;

public sealed class DeclineReferralCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeclineReferralCommand, Result>
{
    public async Task<Result> Handle(DeclineReferralCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Referral>();
        var referral = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (referral is null)
            return Result.Failure(Error.NotFound("Referral.NotFound", $"Referral '{request.Id}' was not found."));

        try
        {
            referral.Decline(request.Reason, request.ReasonItemId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("Referral.InvalidStatus", ex.Message));
        }

        repository.Update(referral);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
