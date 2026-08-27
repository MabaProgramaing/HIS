using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Commands.UploadPolicyDocument;

public sealed class UploadPolicyDocumentCommandHandler(IUnitOfWork unitOfWork, IFileStorageService fileStorageService)
    : IRequestHandler<UploadPolicyDocumentCommand, Result<Guid>>
{
    private const string StorageCategory = "hr/policy-documents";

    public async Task<Result<Guid>> Handle(UploadPolicyDocumentCommand request, CancellationToken cancellationToken)
    {
        var storageResult = await fileStorageService.SaveAsync(request.FileContent, request.FileName, StorageCategory, cancellationToken);

        var document = PolicyDocument.Create(
            request.Title, request.Category, request.FileName, request.ContentType,
            storageResult.FileSizeBytes, storageResult.StoragePath, storageResult.Sha256Hash);

        await unitOfWork.Repository<PolicyDocument>().AddAsync(document, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(document.Id);
    }
}
