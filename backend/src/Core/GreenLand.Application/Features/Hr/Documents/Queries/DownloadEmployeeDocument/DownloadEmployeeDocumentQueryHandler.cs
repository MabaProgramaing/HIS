using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;

/// <summary>Records a real audit trail entry on every successful download (spec §177: "Log access to
/// sensitive documents") -- the first HR-business-data-access <see cref="IAuditService"/> caller in this
/// build; everything before this used it for identity/auth events only.</summary>
public sealed class DownloadEmployeeDocumentQueryHandler(
    IApplicationDbContext dbContext, IFileStorageService fileStorageService, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<DownloadEmployeeDocumentQuery, Result<EmployeeDocumentFileDto>>
{
    public async Task<Result<EmployeeDocumentFileDto>> Handle(DownloadEmployeeDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.EmployeeDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<EmployeeDocumentFileDto>(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."));

        var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.HrDocumentDownloaded, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"documentId\":\"{document.Id}\",\"employeeId\":\"{document.EmployeeId}\",\"documentType\":\"{document.DocumentType}\",\"fileName\":\"{document.FileName}\"}}",
            cancellationToken: cancellationToken);

        return Result.Success(new EmployeeDocumentFileDto(stream, document.FileName, document.ContentType));
    }
}
