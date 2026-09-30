using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientChartContext;

public sealed record GetPatientChartContextQuery(Guid PatientId) : IQuery<Result<PatientChartContextDto>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
