using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.RequestConsultation;

public sealed class RequestConsultationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RequestConsultationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RequestConsultationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("Consultation.InvalidEncounter", "The specified encounter does not exist for this patient."));

        if (request.ReferralId is not null)
        {
            var referralExists = await dbContext.Referrals.AsNoTracking()
                .AnyAsync(r => r.Id == request.ReferralId && r.PatientId == request.PatientId, cancellationToken);

            if (!referralExists)
                return Result.Failure<Guid>(Error.Validation("Consultation.InvalidReferral", "The specified referral does not exist for this patient."));
        }

        // Structured entry (policy §16): the coded specialty resolves the text snapshot.
        var requestedSpecialty = request.RequestedSpecialty;
        if (request.RequestedSpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            requestedSpecialty = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(requestedSpecialty))
            return Result.Failure<Guid>(Error.Validation("Consultation.SpecialtyRequired", "Either a specialty reference or a specialty is required."));

        Consultation consultation;

        try
        {
            consultation = Consultation.Create(
                request.PatientId,
                request.EncounterId,
                currentUser.UserId.Value,
                requestedSpecialty,
                request.ClinicalQuestion,
                request.Priority,
                dateTimeProvider.UtcNow,
                request.ReferralId,
                request.RequestedSpecialtyItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Consultation.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<Consultation>();
        await repository.AddAsync(consultation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(consultation.Id);
    }
}
