using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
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

        // Structured entry (policy §16): coded specialty and reason resolve the text snapshots.
        var specialty = request.Specialty;
        if (request.SpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            specialty = resolved.Value;
        }

        var reason = request.Reason;
        if (request.ReasonItemId is { } reasonItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, reasonItemId, "reason-referral", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            reason = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(specialty))
            return Result.Failure<Guid>(Error.Validation("Referral.SpecialtyRequired", "Either a specialty reference or a specialty is required."));

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure<Guid>(Error.Validation("Referral.ReasonRequired", "Either a reason reference or a reason is required."));

        Referral referral;

        try
        {
            referral = Referral.Create(
                request.PatientId,
                request.EncounterId,
                currentUser.UserId.Value,
                specialty,
                reason,
                request.Urgency,
                request.ReferralType,
                request.Direction,
                dateTimeProvider.UtcNow,
                request.ReceivingProviderId,
                request.DiagnosisId,
                request.SupportingNotes,
                request.SpecialtyItemId,
                request.ReasonItemId);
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
