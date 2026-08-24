using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.SendOffer;

public sealed class SendOfferCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SendOfferCommand, Result>
{
    public async Task<Result> Handle(SendOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status != OfferStatus.Approved)
            return Result.Failure(Error.Conflict("Offer.NotApproved", "Only an approved offer can be sent."));

        offer.Send(dateTimeProvider.UtcNow);

        repository.Update(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
