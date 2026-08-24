using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BiometricDevices.DTOs;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Queries.GetBiometricDeviceById;

public sealed record GetBiometricDeviceByIdQuery(Guid Id) : IQuery<Result<BiometricDeviceDto>>, IRequirePermission
{
    public string PermissionCode => "hr:biometric-devices:read";
}
