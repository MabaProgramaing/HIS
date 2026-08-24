using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.CreateBiometricDevice;

public sealed record CreateBiometricDeviceCommand(
    Guid FacilityId,
    Guid? OrgUnitId,
    string DeviceSerial,
    string Name,
    BiometricDeviceType Type,
    string VendorName,
    string? IpAddress,
    string? Location) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:biometric-devices:write";
}
