using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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

        var allergy = Allergy.Create(
            request.PatientId,
            request.Category,
            request.Allergen,
            request.ReactionDescription,
            request.Severity,
            request.Criticality,
            request.VerificationStatus,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
            request.OnsetDate,
            request.Notes);

        var repository = unitOfWork.Repository<Allergy>();
        await repository.AddAsync(allergy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(allergy.Id);
    }
}
