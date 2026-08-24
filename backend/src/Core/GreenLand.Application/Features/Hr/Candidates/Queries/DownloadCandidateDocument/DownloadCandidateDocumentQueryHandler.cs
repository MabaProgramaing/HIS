using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.DownloadCandidateDocument;

public sealed class DownloadCandidateDocumentQueryHandler(IApplicationDbContext dbContext, IFileStorageService fileStorageService)
    : IRequestHandler<DownloadCandidateDocumentQuery, Result<CandidateDocumentFileDto>>
{
    public async Task<Result<CandidateDocumentFileDto>> Handle(DownloadCandidateDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.CandidateDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<CandidateDocumentFileDto>(Error.NotFound("CandidateDocument.NotFound", $"Document '{request.Id}' was not found."));

        var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);

        return Result.Success(new CandidateDocumentFileDto(stream, document.FileName, document.ContentType));
    }
}
