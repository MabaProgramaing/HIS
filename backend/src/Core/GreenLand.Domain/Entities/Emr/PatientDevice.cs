using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Implanted/attached medical device (spec §51) — serial/lot kept for recall traceability.</summary>
public sealed class PatientDevice : AuditableEntity
{
    public Guid PatientId { get; private set; }

    /// <summary>Coded device type ("device-type" catalog, policy §16); <see cref="DeviceTypeName"/> keeps the text snapshot.</summary>
    public Guid? DeviceTypeItemId { get; private set; }

    public string DeviceTypeName { get; private set; } = null!;

    public string? Manufacturer { get; private set; }

    public string? Model { get; private set; }

    public string? SerialNumber { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly ImplantedOn { get; private set; }

    public string? ImplantLocation { get; private set; }

    public Guid? AnatomicalStructureId { get; private set; }

    public Guid? SurgeonId { get; private set; }

    public DateOnly? RemovedOn { get; private set; }

    public string? RemovalReason { get; private set; }

    public string? Notes { get; private set; }

    private PatientDevice()
    {
    }

    public static PatientDevice Create(
        Guid patientId,
        string deviceTypeName,
        DateOnly implantedOn,
        Guid? deviceTypeItemId = null,
        string? manufacturer = null,
        string? model = null,
        string? serialNumber = null,
        string? lotNumber = null,
        string? implantLocation = null,
        Guid? anatomicalStructureId = null,
        Guid? surgeonId = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(deviceTypeName))
            throw new ArgumentException("Device type is required.", nameof(deviceTypeName));

        return new PatientDevice
        {
            PatientId = patientId,
            DeviceTypeItemId = deviceTypeItemId,
            DeviceTypeName = deviceTypeName.Trim(),
            Manufacturer = string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer.Trim(),
            Model = string.IsNullOrWhiteSpace(model) ? null : model.Trim(),
            SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim(),
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ImplantedOn = implantedOn,
            ImplantLocation = string.IsNullOrWhiteSpace(implantLocation) ? null : implantLocation.Trim(),
            AnatomicalStructureId = anatomicalStructureId,
            SurgeonId = surgeonId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void RecordRemoval(DateOnly removedOn, string? reason)
    {
        if (RemovedOn is not null)
            throw new InvalidOperationException("This device is already recorded as removed.");

        if (removedOn < ImplantedOn)
            throw new ArgumentException("Removal cannot precede implantation.", nameof(removedOn));

        RemovedOn = removedOn;
        RemovalReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
