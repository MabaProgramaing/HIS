using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offers.Commands.ApproveOffer;

public sealed class ApproveOfferCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveOfferCommand, Result>
{
    public async Task<Result> Handle(ApproveOfferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Offer>();

        var offer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (offer is null)
            return Result.Failure(Error.NotFound("Offer.NotFound", $"Offer '{request.Id}' was not found."));

        if (offer.Status != OfferStatus.PendingApproval)
            return Result.Failure(Error.Conflict("Offer.NotPendingApproval", "Only an offer pending approval can be approved."));

        var approverExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ApprovedByEmployeeId, cancellationToken);

        if (!approverExists)
            return Result.Failure(Error.Validation("Offer.InvalidApprover", "The specified approver does not exist."));

        offer.Approve(request.ApprovedByEmployeeId, dateTimeProvider.UtcNow);

        repository.Update(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
