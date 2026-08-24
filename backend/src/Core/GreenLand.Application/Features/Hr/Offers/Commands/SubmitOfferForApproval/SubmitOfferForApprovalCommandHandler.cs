using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.SubmitOfferForApproval;

public sealed class SubmitOfferForApprovalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitOfferForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitOfferForApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status != OfferStatus.Draft)
            return Result.Failure(Error.Conflict("Offer.NotDraft", "Only a draft offer can be submitted for approval."));

        offer.SubmitForApproval();

        repository.Update(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
