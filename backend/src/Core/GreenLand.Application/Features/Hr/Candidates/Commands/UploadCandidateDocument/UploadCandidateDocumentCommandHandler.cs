using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.UploadCandidateDocument;

public sealed class UploadCandidateDocumentCommandHandler(IUnitOfWork unitOfWork, IFileStorageService fileStorageService)
    : IRequestHandler<UploadCandidateDocumentCommand, Result<Guid>>
{
    private const string StorageCategory = "hr/candidate-documents";

    public async Task<Result<Guid>> Handle(UploadCandidateDocumentCommand request, CancellationToken cancellationToken)
    {
        var candidateExists = await unitOfWork.Repository<Candidate>().GetByIdAsync(request.CandidateId, cancellationToken) is not null;

        if (!candidateExists)
            return Result.Failure<Guid>(Error.Validation("Candidate.NotFound", $"Candidate '{request.CandidateId}' was not found."));

        var storageResult = await fileStorageService.SaveAsync(request.FileContent, request.FileName, StorageCategory, cancellationToken);

        var document = CandidateDocument.Create(
            request.CandidateId, request.DocumentType, request.FileName, request.ContentType,
            storageResult.FileSizeBytes, storageResult.StoragePath, storageResult.Sha256Hash);

        await unitOfWork.Repository<CandidateDocument>().AddAsync(document, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(document.Id);
    }
}
