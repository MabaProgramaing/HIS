using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.WithdrawOffer;

public sealed class WithdrawOfferCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<WithdrawOfferCommand, Result>
{
    public async Task<Result> Handle(WithdrawOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status is not (OfferStatus.Draft or OfferStatus.PendingApproval or OfferStatus.Approved or OfferStatus.Sent))
            return Result.Failure(Error.Conflict("Offer.CannotWithdraw", "This offer can no longer be withdrawn."));

        offer.Withdraw(request.Reason);

        repository.Update(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
