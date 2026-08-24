namespace GreenLand.Application.Features.Hr.BiometricDevices.DTOs;

public sealed record BiometricDeviceDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    Guid? OrgUnitId,
    string? OrgUnitName,
    string DeviceSerial,
    string Name,
    string Type,
    string VendorName,
    string? IpAddress,
    string? Location,
    bool IsActive,
    DateTimeOffset? LastSyncAt);
