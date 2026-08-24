using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.AcceptReferral;

public sealed class AcceptReferralCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<AcceptReferralCommand, Result>
{
    public async Task<Result> Handle(AcceptReferralCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Referral>();
        var referral = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (referral is null)
            return Result.Failure(Error.NotFound("Referral.NotFound", $"Referral '{request.Id}' was not found."));

        try
        {
            referral.Accept(request.ReceivingProviderId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Referral.InvalidStatus", ex.Message));
        }

        repository.Update(referral);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
