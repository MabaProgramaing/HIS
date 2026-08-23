using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;

public sealed record GetPatientByIdQuery(Guid Id) : IQuery<Result<PatientDto>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
