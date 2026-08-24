using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Documents.Commands.UploadEmployeeDocument;

/// <summary>
/// Carries the file as a raw <see cref="Stream"/> rather than an ASP.NET Core <c>IFormFile</c> so the
/// Application layer stays free of hosting-model types -- the controller is responsible for extracting
/// the stream from the multipart request.
/// </summary>
public sealed record UploadEmployeeDocumentCommand(
    Guid EmployeeId,
    DocumentType DocumentType,
    string? DocumentNumber,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string? Issuer,
    string? Country,
    ConfidentialityLevel ConfidentialityLevel,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    Guid? SupersedesDocumentId,
    Stream FileContent,
    string FileName,
    string ContentType) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:write";
}
