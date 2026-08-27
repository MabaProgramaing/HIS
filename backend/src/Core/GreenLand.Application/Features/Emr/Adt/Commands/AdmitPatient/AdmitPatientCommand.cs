using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;

public sealed record AdmitPatientCommand(
    Guid PatientId,
    AdmissionType AdmissionType,
    AdmissionSource Source,
    Guid BedId,
    Guid? EncounterId = null,
    Guid? AdmittingDiagnosisId = null,
    string? AdmittingDiagnosisText = null,
    DateTimeOffset? PlannedDischargeAt = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:write";
}
