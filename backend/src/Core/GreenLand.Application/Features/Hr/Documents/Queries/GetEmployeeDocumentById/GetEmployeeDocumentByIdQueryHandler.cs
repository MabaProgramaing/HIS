using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GetEmployeeDocumentById;

public sealed class GetEmployeeDocumentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeDocumentByIdQuery, Result<EmployeeDocumentDto>>
{
    public async Task<Result<EmployeeDocumentDto>> Handle(GetEmployeeDocumentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from d in dbContext.EmployeeDocuments.AsNoTracking()
            where d.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on d.EmployeeId equals e.Id
            select new EmployeeDocumentDto(
                d.Id, d.EmployeeId,
                e.Name.MiddleName == null ? e.Name.FirstName + " " + e.Name.LastName : e.Name.FirstName + " " + e.Name.MiddleName + " " + e.Name.LastName,
                e.EmployeeNumber, d.DocumentType.ToString(), d.DocumentNumber, d.IssueDate, d.ExpiryDate, d.Issuer, d.Country,
                d.Version, d.SupersedesDocumentId, d.IsCurrentVersion, d.VerificationStatus.ToString(), d.VerifiedBy, d.VerifiedAt,
                d.VerificationNotes, d.ConfidentialityLevel.ToString(), d.FileName, d.ContentType, d.FileSizeBytes, d.Sha256Hash,
                d.RelatedEntityType, d.RelatedEntityId, d.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<EmployeeDocumentDto>(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
