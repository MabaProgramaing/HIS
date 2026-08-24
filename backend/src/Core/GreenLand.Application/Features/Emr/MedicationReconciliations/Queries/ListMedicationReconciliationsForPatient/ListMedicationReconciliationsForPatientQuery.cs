using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationReconciliations.DTOs;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.Queries.ListMedicationReconciliationsForPatient;

public sealed record ListMedicationReconciliationsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<MedicationReconciliationDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:medication-reconciliation:read";
}
