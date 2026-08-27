using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.DownloadPolicyDocument;

public sealed class DownloadPolicyDocumentQueryHandler(IApplicationDbContext dbContext, IFileStorageService fileStorageService)
    : IRequestHandler<DownloadPolicyDocumentQuery, Result<PolicyDocumentFileDto>>
{
    public async Task<Result<PolicyDocumentFileDto>> Handle(DownloadPolicyDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.PolicyDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<PolicyDocumentFileDto>(Error.NotFound("PolicyDocument.NotFound", $"Policy document '{request.Id}' was not found."));

        var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);

        return Result.Success(new PolicyDocumentFileDto(stream, document.FileName, document.ContentType));
    }
}
