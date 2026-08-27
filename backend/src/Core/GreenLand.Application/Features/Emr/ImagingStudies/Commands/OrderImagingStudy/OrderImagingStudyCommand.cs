using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Commands.OrderImagingStudy;

public sealed record OrderImagingStudyCommand(
    Guid PatientId,
    ImagingModality Modality,
    string BodyPart,
    Laterality Laterality,
    string Indication,
    Guid? EncounterId,
    Guid? ClinicalOrderId,
    DateTimeOffset? RequestedAt,
    Guid? RelatedDiagnosisId,
    string? ExternalImageReference,
    bool IsExternal,
    string? SourceFacility,
    string? StudyInstanceUid = null,
    string? SeriesInstanceUid = null,
    string? SopInstanceUid = null,
    Guid? RadiologyStudyDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:write";
}
