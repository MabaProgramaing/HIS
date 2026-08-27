using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PolicyDocuments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.ListPolicyDocuments;

public sealed class ListPolicyDocumentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPolicyDocumentsQuery, Result<IReadOnlyList<PolicyDocumentDto>>>
{
    public async Task<Result<IReadOnlyList<PolicyDocumentDto>>> Handle(ListPolicyDocumentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PolicyDocuments.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(d => d.IsActive);

        var documents = await query
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new PolicyDocumentDto(d.Id, d.Title, d.Category, d.FileName, d.ContentType, d.FileSizeBytes, d.IsActive, d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PolicyDocumentDto>>(documents);
    }
}
