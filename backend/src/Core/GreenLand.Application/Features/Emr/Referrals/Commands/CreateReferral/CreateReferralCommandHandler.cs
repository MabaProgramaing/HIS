using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;

public sealed class CreateReferralCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateReferralCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateReferralCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("Referral.InvalidEncounter", "The specified encounter does not exist for this patient."));

        Referral referral;

        try
        {
            referral = Referral.Create(
                request.PatientId,
                request.EncounterId,
                currentUser.UserId.Value,
                request.Specialty,
                request.Reason,
                request.Urgency,
                request.ReferralType,
                request.Direction,
                dateTimeProvider.UtcNow,
                request.ReceivingProviderId,
                request.DiagnosisId,
                request.SupportingNotes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Referral.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<Referral>();
        await repository.AddAsync(referral, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(referral.Id);
    }
}
