using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Procedures.Commands.RecordProcedure;

public sealed record RecordProcedureCommand(
    Guid PatientId,
    string? ProcedureName,
    DateTimeOffset PerformedAt,
    Guid? ProcedureDefinitionId = null,
    Guid? EncounterId = null,
    Guid? ClinicalOrderId = null,
    Guid? IndicationDiagnosisId = null,
    string? Indication = null,
    string? Location = null,
    string? Assistants = null,
    string? Findings = null,
    string? Complications = null,
    ProcedureOutcome? Outcome = null,
    string? MaterialsUsed = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:procedures:write";
}
