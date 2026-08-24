using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.Commands.PerformMedicationReconciliation;

public sealed record PerformMedicationReconciliationCommand(
    Guid PatientId,
    Guid EncounterId,
    Guid MedicationOrderId,
    MedicationTransitionType TransitionType,
    MedicationReconciliationClassification Classification,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:medication-reconciliation:write";
}
