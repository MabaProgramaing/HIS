using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;

public sealed class RecordAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        if (request.EncounterId is not null)
        {
            var encounterExists = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

            if (!encounterExists)
                return Result.Failure<Guid>(Error.Validation("Assessment.InvalidEncounter", "The specified encounter does not exist for this patient."));
        }

        // Structured entry (policy §16): coded values resolve the text snapshots.
        var assessmentType = request.AssessmentType;
        if (request.AssessmentTypeItemId is { } assessmentTypeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, assessmentTypeItemId, "assessment-type", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            assessmentType = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(assessmentType))
            return Result.Failure<Guid>(Error.Validation("Assessment.TypeRequired", "Either an assessment-type reference or an assessment type is required."));

        var assessment = Assessment.Create(
            request.PatientId,
            assessmentType,
            request.Findings,
            currentUser.UserId.Value,
            dateTimeProvider.UtcNow,
            request.EncounterId,
            request.Score,
            request.Interpretation,
            request.Notes,
            request.AssessmentTypeItemId);

        var repository = unitOfWork.Repository<Assessment>();
        await repository.AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
