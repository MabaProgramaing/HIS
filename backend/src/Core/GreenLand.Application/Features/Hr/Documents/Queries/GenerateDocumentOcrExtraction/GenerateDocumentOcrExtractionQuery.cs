using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GenerateDocumentOcrExtraction;

/// <summary>
/// Carries the file as a raw <see cref="Stream"/> (same convention as
/// <see cref="Commands.UploadEmployeeDocument.UploadEmployeeDocumentCommand"/>) -- nothing is persisted here,
/// this only reads the file to suggest values for the upload/create form the caller already has open.
/// </summary>
public sealed record GenerateDocumentOcrExtractionQuery(Stream FileContent, string ContentType)
    : IQuery<Result<DocumentOcrExtractionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:write";
}
