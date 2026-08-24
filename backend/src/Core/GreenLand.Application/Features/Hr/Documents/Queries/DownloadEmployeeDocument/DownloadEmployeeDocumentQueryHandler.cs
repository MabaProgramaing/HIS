using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;

public sealed class DownloadEmployeeDocumentQueryHandler(IApplicationDbContext dbContext, IFileStorageService fileStorageService)
    : IRequestHandler<DownloadEmployeeDocumentQuery, Result<EmployeeDocumentFileDto>>
{
    public async Task<Result<EmployeeDocumentFileDto>> Handle(DownloadEmployeeDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.EmployeeDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<EmployeeDocumentFileDto>(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."));

        var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);

        return Result.Success(new EmployeeDocumentFileDto(stream, document.FileName, document.ContentType));
    }
}
