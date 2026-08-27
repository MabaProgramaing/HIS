using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.OrderImagingStudy;

public sealed class OrderImagingStudyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<OrderImagingStudyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(OrderImagingStudyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured study reference (policy §12): the selected definition must be an active
        // catalog entry; modality/body-part stay as entered (the form derives them from it).
        if (request.RadiologyStudyDefinitionId is { } definitionId)
        {
            var definitionActive = await dbContext.RadiologyStudyDefinitions.AsNoTracking()
                .AnyAsync(d => d.Id == definitionId && d.IsActive, cancellationToken);
            if (!definitionActive)
                return Result.Failure<Guid>(Error.Validation("ImagingStudy.InvalidStudy", "The selected radiology study is not an active catalog entry."));
        }

        ImagingStudy study;

        try
        {
            study = ImagingStudy.Create(
                request.PatientId,
                request.Modality,
                request.BodyPart,
                request.Laterality,
                currentUser.UserId.Value,
                request.Indication,
                request.EncounterId,
                request.ClinicalOrderId,
                request.RequestedAt,
                request.RelatedDiagnosisId,
                request.ExternalImageReference,
                request.IsExternal,
                request.SourceFacility,
                request.StudyInstanceUid,
                request.SeriesInstanceUid,
                request.SopInstanceUid,
                request.RadiologyStudyDefinitionId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ImagingStudy.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<ImagingStudy>();
        await repository.AddAsync(study, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(study.Id);
    }
}
