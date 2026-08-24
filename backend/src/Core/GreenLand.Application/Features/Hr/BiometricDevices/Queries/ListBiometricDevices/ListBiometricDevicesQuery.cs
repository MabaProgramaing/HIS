using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BiometricDevices.DTOs;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Queries.ListBiometricDevices;

public sealed record ListBiometricDevicesQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<BiometricDeviceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:biometric-devices:read";
}
