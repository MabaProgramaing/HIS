using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.UpdateBiometricDevice;

public sealed record UpdateBiometricDeviceCommand(
    Guid Id,
    string Name,
    BiometricDeviceType Type,
    string VendorName,
    string? IpAddress,
    string? Location,
    Guid? OrgUnitId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:biometric-devices:write";
}
