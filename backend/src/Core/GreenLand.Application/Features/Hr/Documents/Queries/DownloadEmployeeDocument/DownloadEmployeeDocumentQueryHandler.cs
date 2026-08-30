using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;

/// <summary>Enforces <see cref="ConfidentialityLevel.Restricted"/> (spec §177) as a real access gate --
/// requires <c>EmployeeDocumentDto.RestrictedPermissionCode</c> in addition to the blanket
/// <c>hr:documents:read</c> this query is otherwise gated on -- and records a real audit trail entry on
/// every download attempt, successful or denied (spec §177: "Log access to sensitive documents"); the first
/// HR-business-data-access <see cref="IAuditService"/> caller in this build used it for successes only,
/// everything before that used it for identity/auth events only.</summary>
public sealed class DownloadEmployeeDocumentQueryHandler(
    IApplicationDbContext dbContext, IFileStorageService fileStorageService, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<DownloadEmployeeDocumentQuery, Result<EmployeeDocumentFileDto>>
{
    public async Task<Result<EmployeeDocumentFileDto>> Handle(DownloadEmployeeDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.EmployeeDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<EmployeeDocumentFileDto>(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."));

        if (document.ConfidentialityLevel == ConfidentialityLevel.Restricted
            && !currentUser.HasPermission(EmployeeDocumentDto.RestrictedPermissionCode))
        {
            await auditService.RecordAsync(
                AuditEventTypes.HrDocumentDownloaded, AuditResults.Failure,
                actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
                metadata: $"{{\"documentId\":\"{document.Id}\",\"employeeId\":\"{document.EmployeeId}\",\"documentType\":\"{document.DocumentType}\",\"fileName\":\"{document.FileName}\",\"reason\":\"RestrictedAccessDenied\"}}",
                cancellationToken: cancellationToken);

            return Result.Failure<EmployeeDocumentFileDto>(Error.Forbidden(
                "Document.RestrictedAccessDenied", "This document is classified Restricted and requires additional permission to download."));
        }

        var stream = await fileStorageService.OpenReadAsync(document.StoragePath, cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.HrDocumentDownloaded, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"documentId\":\"{document.Id}\",\"employeeId\":\"{document.EmployeeId}\",\"documentType\":\"{document.DocumentType}\",\"fileName\":\"{document.FileName}\"}}",
            cancellationToken: cancellationToken);

        return Result.Success(new EmployeeDocumentFileDto(stream, document.FileName, document.ContentType));
    }
}
