using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Diagnoses.DTOs;

namespace GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForEncounter;

public sealed record ListDiagnosesForEncounterQuery(Guid EncounterId) : IQuery<Result<IReadOnlyList<DiagnosisDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:diagnoses:read";
}
