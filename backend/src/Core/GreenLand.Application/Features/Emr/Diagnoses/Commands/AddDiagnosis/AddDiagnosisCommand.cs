using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;

public sealed record AddDiagnosisCommand(
    Guid PatientId,
    Guid EncounterId,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    string ClinicalText,
    DiagnosisType DiagnosisType,
    Guid? ProblemId,
    Guid? ProviderId,
    Guid? DiagnosisDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:diagnoses:write";
}
