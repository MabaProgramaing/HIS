using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.RecordLaboratoryResult;

public sealed record RecordLaboratoryResultCommand(
    Guid PatientId,
    Guid ClinicalOrderId,
    LaboratoryDomain Domain,
    string? TestName,
    string? Panel,
    string? SpecimenInfo,
    DateTimeOffset? CollectedAt,
    DateTimeOffset? ResultedAt,
    decimal? NumericResult,
    string? TextResult,
    string? Unit,
    string? ReferenceRange,
    bool AbnormalFlag,
    bool CriticalFlag,
    string? Interpretation,
    string? PerformingLaboratory,
    string? Comments,
    Guid? LabTestDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:write";
}
