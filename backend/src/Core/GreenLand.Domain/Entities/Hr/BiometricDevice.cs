using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A registered attendance-capture device (spec §25, §134). The device abstraction itself is the
/// fact that <see cref="RawAttendanceTransaction"/> ingestion normalizes every vendor's punches into the
/// same shape against this catalog entry -- <see cref="VendorName"/> is free text rather than a fixed
/// enum specifically so the domain never hardcodes a single manufacturer's integration.</summary>
public sealed class BiometricDevice : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public string DeviceSerial { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public BiometricDeviceType Type { get; private set; }

    public string VendorName { get; private set; } = null!;

    public string? IpAddress { get; private set; }

    public string? Location { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset? LastSyncAt { get; private set; }

    private BiometricDevice()
    {
    }

    public static BiometricDevice Create(
        Guid facilityId, Guid? orgUnitId, string deviceSerial, string name, BiometricDeviceType type, string vendorName, string? ipAddress, string? location)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (string.IsNullOrWhiteSpace(deviceSerial))
            throw new ArgumentException("Device serial is required.", nameof(deviceSerial));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Device name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(vendorName))
            throw new ArgumentException("Vendor name is required.", nameof(vendorName));

        return new BiometricDevice
        {
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            DeviceSerial = deviceSerial.Trim(),
            Name = name.Trim(),
            Type = type,
            VendorName = vendorName.Trim(),
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, BiometricDeviceType type, string vendorName, string? ipAddress, string? location, Guid? orgUnitId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Device name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(vendorName))
            throw new ArgumentException("Vendor name is required.", nameof(vendorName));

        Name = name.Trim();
        Type = type;
        VendorName = vendorName.Trim();
        IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        OrgUnitId = orgUnitId;
    }

    public void RecordSync(DateTimeOffset syncedAt) => LastSyncAt = syncedAt;

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
