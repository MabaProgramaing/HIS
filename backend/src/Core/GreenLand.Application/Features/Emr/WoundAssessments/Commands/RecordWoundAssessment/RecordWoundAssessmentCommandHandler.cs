using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;

public sealed class RecordWoundAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordWoundAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordWoundAssessmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured entry (policy §16): coded values resolve the text snapshots.
        var woundType = request.WoundType;
        if (request.WoundTypeItemId is { } woundTypeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, woundTypeItemId, "wound-type", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            woundType = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(woundType))
            return Result.Failure<Guid>(Error.Validation("WoundAssessment.TypeRequired", "Either a wound-type reference or a wound type is required."));

        var stage = request.Stage;
        if (request.StageItemId is { } stageItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, stageItemId, "wound-stage", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            stage = resolved.Value;
        }

        WoundAssessment assessment;

        try
        {
            assessment = WoundAssessment.Create(
                request.PatientId,
                request.Location,
                woundType,
                currentUser.UserId.Value,
                dateTimeProvider.UtcNow,
                request.EncounterId,
                request.AnatomicalStructureId,
                request.Laterality,
                request.LengthCm,
                request.WidthCm,
                request.DepthCm,
                stage,
                request.Appearance,
                request.Exudate,
                request.Odor,
                request.SurroundingSkin,
                request.Pain,
                request.Treatment,
                request.Dressing,
                request.FollowUpDate,
                request.WoundTypeItemId,
                request.StageItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("WoundAssessment.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<WoundAssessment>();
        await repository.AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
