using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.GetDocumentContent;

public sealed class GetDocumentContentQueryHandler(IApplicationDbContext dbContext, IFileStorageService fileStorage)
    : IRequestHandler<GetDocumentContentQuery, Result<DocumentContentResult>>
{
    public async Task<Result<DocumentContentResult>> Handle(GetDocumentContentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.ClinicalDocuments.AsNoTracking()
            .Where(d => d.Id == request.Id)
            .Select(d => new { d.StorageKey, d.FileName, d.ContentType })
            .FirstOrDefaultAsync(cancellationToken);

        if (document is null)
            return Result.Failure<DocumentContentResult>(Error.NotFound("ClinicalDocument.NotFound", $"Document '{request.Id}' was not found."));

        var content = await fileStorage.OpenReadAsync(document.StorageKey, cancellationToken);

        return Result.Success(new DocumentContentResult(content, document.FileName, document.ContentType));
    }
}
