using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Commands.UploadEmployeeDocument;

public sealed class UploadEmployeeDocumentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IFileStorageService fileStorageService)
    : IRequestHandler<UploadEmployeeDocumentCommand, Result<Guid>>
{
    private const string StorageCategory = "hr/employee-documents";

    public async Task<Result<Guid>> Handle(UploadEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Document.InvalidEmployee", "The specified employee does not exist."));

        var repository = unitOfWork.Repository<EmployeeDocument>();

        var version = 1;
        EmployeeDocument? supersededDocument = null;

        if (request.SupersedesDocumentId is not null)
        {
            supersededDocument = await repository.GetByIdAsync(request.SupersedesDocumentId.Value, cancellationToken);

            if (supersededDocument is null || supersededDocument.EmployeeId != request.EmployeeId)
                return Result.Failure<Guid>(Error.Validation("Document.InvalidSupersedes", "The document being superseded does not exist for this employee."));

            if (!supersededDocument.IsCurrentVersion)
                return Result.Failure<Guid>(Error.Conflict("Document.NotCurrentVersion", "Only the current version of a document can be superseded."));

            version = supersededDocument.Version + 1;
        }

        var storageResult = await fileStorageService.SaveAsync(request.FileContent, request.FileName, StorageCategory, cancellationToken);

        var document = EmployeeDocument.Create(
            request.EmployeeId,
            request.DocumentType,
            request.DocumentNumber,
            request.IssueDate,
            request.ExpiryDate,
            request.Issuer,
            request.Country,
            request.ConfidentialityLevel,
            request.FileName,
            request.ContentType,
            storageResult.FileSizeBytes,
            storageResult.StoragePath,
            storageResult.Sha256Hash,
            request.RelatedEntityType,
            request.RelatedEntityId,
            version,
            request.SupersedesDocumentId);

        await repository.AddAsync(document, cancellationToken);

        if (supersededDocument is not null)
        {
            supersededDocument.MarkSuperseded();
            repository.Update(supersededDocument);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(document.Id);
    }
}
