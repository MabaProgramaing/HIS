using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PatientDevices.DTOs;

namespace GreenLand.Application.Features.Emr.PatientDevices.Queries;

public sealed record ListDevicesForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<PatientDeviceDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:devices:read";
}
