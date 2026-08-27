namespace GreenLand.Application.Features.Emr.PatientDevices.DTOs;

public sealed record PatientDeviceDto(
    Guid Id,
    Guid PatientId,
    Guid? DeviceTypeItemId,
    string DeviceTypeName,
    string? Manufacturer,
    string? Model,
    string? SerialNumber,
    string? LotNumber,
    DateOnly ImplantedOn,
    string? ImplantLocation,
    Guid? AnatomicalStructureId,
    Guid? SurgeonId,
    DateOnly? RemovedOn,
    string? RemovalReason,
    string? Notes);
