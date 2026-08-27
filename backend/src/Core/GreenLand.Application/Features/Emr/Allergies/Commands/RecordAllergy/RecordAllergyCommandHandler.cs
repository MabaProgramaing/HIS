using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;

public sealed class RecordAllergyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordAllergyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordAllergyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured entry (policy §27): a catalog reference resolves to its snapshot name; the
        // reference id stays the authoritative relationship.
        var allergenName = request.Allergen?.Trim();
        if (request.AllergenItemId is { } allergenItemId)
        {
            var resolvedAllergen = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, allergenItemId, "allergen", cancellationToken);
            if (resolvedAllergen.IsFailure)
                return Result.Failure<Guid>(resolvedAllergen.FirstError);
            allergenName = resolvedAllergen.Value;
        }

        var reactionName = request.ReactionDescription?.Trim();
        if (request.ReactionItemId is { } reactionItemId)
        {
            var resolvedReaction = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, reactionItemId, "allergy-reaction", cancellationToken);
            if (resolvedReaction.IsFailure)
                return Result.Failure<Guid>(resolvedReaction.FirstError);
            reactionName = resolvedReaction.Value;
        }

        var allergy = Allergy.Create(
            request.PatientId,
            request.Category,
            allergenName!,
            reactionName!,
            request.Severity,
            request.Criticality,
            request.VerificationStatus,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
            request.OnsetDate,
            request.Notes,
            request.AllergenItemId,
            request.ReactionItemId);

        var repository = unitOfWork.Repository<Allergy>();
        await repository.AddAsync(allergy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(allergy.Id);
    }
}
