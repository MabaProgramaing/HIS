using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GetExpiringDocuments;

public sealed class GetExpiringDocumentsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetExpiringDocumentsQuery, Result<PagedResult<EmployeeDocumentDto>>>
{
    public async Task<Result<PagedResult<EmployeeDocumentDto>>> Handle(GetExpiringDocumentsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var query = dbContext.EmployeeDocuments.AsNoTracking()
            .Where(d => d.IsCurrentVersion && d.ExpiryDate != null && d.ExpiryDate >= today && d.ExpiryDate <= horizon);

        var joined =
            from d in query
            join e in dbContext.Employees.AsNoTracking() on d.EmployeeId equals e.Id
            orderby d.ExpiryDate, d.Id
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
