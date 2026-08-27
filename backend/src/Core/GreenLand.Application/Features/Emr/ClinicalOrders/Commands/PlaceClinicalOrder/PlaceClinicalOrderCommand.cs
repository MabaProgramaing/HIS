using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;

public sealed record PlaceClinicalOrderCommand(
    Guid PatientId,
    Guid EncounterId,
    OrderType OrderType,
    OrderPriority Priority,
    string ClinicalIndication,
    DateTimeOffset? RequestedAt,
    string? Instructions,
    Guid? RelatedDiagnosisId,
    Guid? LabTestDefinitionId = null,
    Guid? RadiologyStudyDefinitionId = null,
    Guid? ProcedureDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:write";
}
