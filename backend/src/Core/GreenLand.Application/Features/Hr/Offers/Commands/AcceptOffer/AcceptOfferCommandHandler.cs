using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offers.Commands.AcceptOffer;

/// <summary>Accepting an offer is the candidate's "electronic acceptance" (spec §16) -- <see cref="Offer.CandidateSignedAt"/> is signed-by/signed-at metadata, the same honest substitute used for contract signatures until a real e-signature provider is chosen. It also advances the application to the Accepted stage in the same transaction.</summary>
public sealed class AcceptOfferCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcceptOfferCommand, Result>
{
    public async Task<Result> Handle(AcceptOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status != OfferStatus.Sent)
            return Result.Failure(Error.Conflict("Offer.NotSent", "Only a sent offer can be accepted."));

        var now = dateTimeProvider.UtcNow;
        offer.Accept(now, now);

        repository.Update(offer);

        var applicationRepository = unitOfWork.Repository<JobApplication>();
        var application = await applicationRepository.GetByIdAsync(offer.ApplicationId, cancellationToken);

        if (application is not null && application.IsActive && application.Stage != ApplicationStage.Accepted)
        {
            var fromStage = application.Stage;

            application.MoveToStage(ApplicationStage.Accepted, now);
            applicationRepository.Update(application);

            var history = ApplicationStageHistory.Create(application.Id, fromStage, ApplicationStage.Accepted, now, null, "Offer accepted");
            await unitOfWork.Repository<ApplicationStageHistory>().AddAsync(history, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
