using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;

public sealed record RecordAssessmentCommand(
    Guid PatientId,
    string? AssessmentType,
    string Findings,
    Guid? EncounterId,
    decimal? Score,
    string? Interpretation,
    string? Notes,
    Guid? AssessmentTypeItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:assessments:write";
}
