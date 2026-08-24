using System.Security.Cryptography;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.UploadDocument;

/// <summary>
/// Expects a seekable Content stream (the controller buffers the upload into a MemoryStream) --
/// the checksum is computed first, which consumes the stream, then it's rewound before the bytes
/// are handed to IFileStorageService.
/// </summary>
public sealed class UploadDocumentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IFileStorageService fileStorage, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<UploadDocumentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(UploadDocumentCommand request, CancellationToken cancellationToken)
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
                return Result.Failure<Guid>(Error.Validation("ClinicalDocument.InvalidEncounter", "The specified encounter does not exist for this patient."));
        }

        var checksum = Convert.ToHexString(await SHA256.HashDataAsync(request.Content, cancellationToken)).ToLowerInvariant();
        request.Content.Position = 0;

        var storageKey = (await fileStorage.SaveAsync(request.Content, request.FileName, "emr/clinical-documents", cancellationToken)).StoragePath;

        ClinicalDocument document;

        try
        {
            document = ClinicalDocument.Create(
                request.PatientId,
                request.DocumentType,
                request.FileName,
                request.ContentType,
                request.FileSizeBytes,
                checksum,
                fileStorage.ProviderName,
                storageKey,
                currentUser.UserId.Value,
                dateTimeProvider.UtcNow,
                request.EncounterId,
                request.DocumentDate,
                request.SourceFacility,
                request.SourceProvider,
                request.Department,
                request.Description,
                request.ConfidentialityLevel,
                request.DiagnosisId,
                request.RelatedEntityType,
                request.RelatedEntityId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ClinicalDocument.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<ClinicalDocument>();
        await repository.AddAsync(document, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(document.Id);
    }
}
