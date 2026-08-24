using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Vitals.DTOs;

namespace GreenLand.Application.Features.Emr.Vitals.Queries.GetLatestVitalSignsForPatient;

public sealed record GetLatestVitalSignsForPatientQuery(Guid PatientId)
    : IQuery<Result<VitalSignsDto?>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}
