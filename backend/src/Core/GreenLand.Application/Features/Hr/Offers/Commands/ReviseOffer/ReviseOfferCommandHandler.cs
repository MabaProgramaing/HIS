using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.ReviseOffer;

/// <summary>Mirrors <c>ReviseContractCommandHandler</c>'s version/supersede pattern (spec §16 "Versioning"): the prior offer is only flipped to Superseded once the revision is created, and stays authoritative until then.</summary>
public sealed class ReviseOfferCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseOfferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var priorOffer = await repository.GetByIdAsync(request.OfferId, cancellationToken);

        if (priorOffer is null)
            return Result.Failure<Guid>(Error.NotFound("Offer.NotFound", $"Offer '{request.OfferId}' was not found."));

        if (priorOffer.Status is not (OfferStatus.Draft or OfferStatus.PendingApproval or OfferStatus.Approved or OfferStatus.Sent))
            return Result.Failure<Guid>(Error.Conflict("Offer.CannotRevise", "This offer can no longer be revised."));

        // Last 8 chars, not first -- a version-7 GUID's leading chars are a millisecond timestamp that stays
        // identical for ~65 seconds, which would collide for two offers created moments apart.
        var newOfferNumber = $"OFR-{dateTimeProvider.UtcNow:yyyyMMdd}-{Guid.CreateVersion7().ToString()[^8..]}".ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new OfferByNumberSpec(newOfferNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Offer.NumberTaken", $"Offer number '{newOfferNumber}' is already in use."));

        var revisedOffer = Offer.Create(
            newOfferNumber, priorOffer.ApplicationId, request.PositionId, request.ContractType, request.Salary, request.AllowancesTotal,
            request.BenefitsSummary, request.JoiningDate, request.ProbationMonths, request.Conditions, request.ExpiryDate,
            priorOffer.Version + 1, priorOffer.Id);

        await repository.AddAsync(revisedOffer, cancellationToken);

        priorOffer.MarkSuperseded();
        repository.Update(priorOffer);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revisedOffer.Id);
    }
}
