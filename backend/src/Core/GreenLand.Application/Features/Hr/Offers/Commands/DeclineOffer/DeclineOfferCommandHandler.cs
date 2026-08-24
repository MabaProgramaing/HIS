using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.DeclineOffer;

public sealed class DeclineOfferCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<DeclineOfferCommand, Result>
{
    public async Task<Result> Handle(DeclineOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status != OfferStatus.Sent)
            return Result.Failure(Error.Conflict("Offer.NotSent", "Only a sent offer can be declined."));

        offer.Decline(request.Reason, dateTimeProvider.UtcNow);

        repository.Update(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
