using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalDocuments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.ListDocumentsForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListDocumentsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDocumentsForPatientQuery, Result<CursorPagedResult<ClinicalDocumentDto>>>
{
    public async Task<Result<CursorPagedResult<ClinicalDocumentDto>>> Handle(ListDocumentsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalDocuments.AsNoTracking().Where(d => d.PatientId == request.PatientId);

        if (request.DocumentType is not null)
            query = query.Where(d => d.DocumentType == request.DocumentType);

        if (request.AfterId is not null)
        {
            var afterDocument = await dbContext.ClinicalDocuments.AsNoTracking()
                .Where(d => d.Id == request.AfterId)
                .Select(d => new { d.CreatedAt, d.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterDocument is not null)
            {
                query = query.Where(d => d.CreatedAt < afterDocument.CreatedAt
                    || (d.CreatedAt == afterDocument.CreatedAt && d.Id.CompareTo(afterDocument.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var documents = await query
            .OrderByDescending(d => d.CreatedAt).ThenBy(d => d.Id)
            .Take(pageSize + 1)
            .Select(d => new ClinicalDocumentDto(
                d.Id, d.PatientId, d.EncounterId, d.DocumentType.ToString(), d.FileName, d.ContentType, d.FileSizeBytes, d.Checksum,
                d.DocumentDate, d.UploadedAt, d.UploadedBy, d.SourceFacility, d.SourceProvider, d.Department, d.Description,
                d.ConfidentialityLevel.ToString(), d.DiagnosisId, d.RelatedEntityType, d.RelatedEntityId, d.VerificationStatus.ToString(),
                d.VerifiedBy, d.VerifiedAt, d.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = documents.Count > pageSize;
        var pageItems = hasMore ? documents.Take(pageSize).ToList() : documents;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ClinicalDocumentDto>(pageItems, nextCursor));
    }
}
