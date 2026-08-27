using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.PatientDevices.Commands;

public sealed record RecordPatientDeviceCommand(
    Guid PatientId,
    string? DeviceTypeName,
    DateOnly ImplantedOn,
    Guid? DeviceTypeItemId = null,
    string? Manufacturer = null,
    string? Model = null,
    string? SerialNumber = null,
    string? LotNumber = null,
    string? ImplantLocation = null,
    Guid? AnatomicalStructureId = null,
    Guid? SurgeonId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:devices:write";
}

public sealed record RecordDeviceRemovalCommand(Guid DeviceId, DateOnly RemovedOn, string? Reason = null)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:devices:write";
}
