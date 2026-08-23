using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicalHistory.DTOs;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Queries.GetMedicalHistoryForPatient;

public sealed record GetMedicalHistoryForPatientQuery(Guid PatientId) : IQuery<Result<MedicalHistoryDto>>, IRequirePermission
{
    public string PermissionCode => "emr:history:read";
}
