using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.ListEmployeeDocuments;

public sealed class ListEmployeeDocumentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeDocumentsQuery, Result<PagedResult<EmployeeDocumentDto>>>
{
    public async Task<Result<PagedResult<EmployeeDocumentDto>>> Handle(ListEmployeeDocumentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EmployeeDocuments.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(d => d.EmployeeId == request.EmployeeId);

        if (request.DocumentType is not null)
            query = query.Where(d => d.DocumentType == request.DocumentType);

        if (request.CurrentVersionOnly)
            query = query.Where(d => d.IsCurrentVersion);

        var joined =
            from d in query
            join e in dbContext.Employees.AsNoTracking() on d.EmployeeId equals e.Id
            orderby d.CreatedAt descending, d.Id
            select new { d, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new EmployeeDocumentDto(
                x.d.Id, x.d.EmployeeId,
                x.e.Name.MiddleName == null ? x.e.Name.FirstName + " " + x.e.Name.LastName : x.e.Name.FirstName + " " + x.e.Name.MiddleName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber, x.d.DocumentType.ToString(), x.d.DocumentNumber, x.d.IssueDate, x.d.ExpiryDate, x.d.Issuer, x.d.Country,
                x.d.Version, x.d.SupersedesDocumentId, x.d.IsCurrentVersion, x.d.VerificationStatus.ToString(), x.d.VerifiedBy, x.d.VerifiedAt,
                x.d.VerificationNotes, x.d.ConfidentialityLevel.ToString(), x.d.FileName, x.d.ContentType, x.d.FileSizeBytes, x.d.Sha256Hash,
                x.d.RelatedEntityType, x.d.RelatedEntityId, x.d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<EmployeeDocumentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
