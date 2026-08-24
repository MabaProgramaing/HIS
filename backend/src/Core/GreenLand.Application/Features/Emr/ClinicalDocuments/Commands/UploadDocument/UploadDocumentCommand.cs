using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.UploadDocument;

public sealed record UploadDocumentCommand(
    Guid PatientId,
    Stream Content,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    ClinicalDocumentType DocumentType,
    Guid? EncounterId,
    DateOnly? DocumentDate,
    string? SourceFacility,
    string? SourceProvider,
    string? Department,
    string? Description,
    DocumentConfidentialityLevel ConfidentialityLevel,
    Guid? DiagnosisId,
    string? RelatedEntityType,
    Guid? RelatedEntityId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:documents:write";
}
