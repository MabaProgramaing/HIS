using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offers.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offers.Commands.CreateOffer;

public sealed class CreateOfferCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateOfferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOfferCommand request, CancellationToken cancellationToken)
    {
        var application = await dbContext.JobApplications.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure<Guid>(Error.Validation("Offer.InvalidApplication", "The specified application does not exist."));

        if (!application.IsActive)
            return Result.Failure<Guid>(Error.Conflict("Offer.ApplicationNotActive", "This application has already reached a terminal stage."));

        var position = await dbContext.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Offer.InvalidPosition", "The specified position does not exist."));

        var repository = unitOfWork.Repository<Offer>();

        // Last 8 chars, not first -- a version-7 GUID's leading chars are a millisecond timestamp that stays
        // identical for ~65 seconds, which would collide for two offers created moments apart.
        var offerNumber = $"OFR-{dateTimeProvider.UtcNow:yyyyMMdd}-{Guid.CreateVersion7().ToString()[^8..]}".ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new OfferByNumberSpec(offerNumber), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Offer.NumberTaken", $"Offer number '{offerNumber}' is already in use."));

        var offer = Offer.Create(
            offerNumber, request.ApplicationId, request.PositionId, request.ContractType, request.Salary, request.AllowancesTotal,
            request.BenefitsSummary, request.JoiningDate, request.ProbationMonths, request.Conditions, request.ExpiryDate);

        await repository.AddAsync(offer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(offer.Id);
    }
}
