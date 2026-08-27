using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Queries;

public sealed record ListMedicationAdministrationsForPatientQuery(Guid PatientId, MedicationAdministrationStatus? Status = null)
    : IQuery<Result<IReadOnlyList<MedicationAdministrationDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:mar:read";
}
