using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Triage.DTOs;

namespace GreenLand.Application.Features.Emr.Triage.Queries;

public sealed record ListTriageForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<TriageAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:triage:read";
}
