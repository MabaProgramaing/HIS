using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;

public sealed record RecordWoundAssessmentCommand(
    Guid PatientId,
    string Location,
    string? WoundType,
    Guid? EncounterId,
    Guid? AnatomicalStructureId,
    Laterality Laterality,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? DepthCm,
    string? Stage,
    string? Appearance,
    string? Exudate,
    string? Odor,
    string? SurroundingSkin,
    int? Pain,
    string? Treatment,
    string? Dressing,
    DateOnly? FollowUpDate,
    Guid? WoundTypeItemId = null,
    Guid? StageItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:wound-assessments:write";
}
