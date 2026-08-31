using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;

public sealed record OpenEncounterCommand(
    Guid PatientId,
    EncounterType EncounterType,
    string Reason,
    string Facility,
    string? ChiefComplaint,
    string? Department,
    Guid? ProviderId,
    string? Location,
    Guid? DepartmentItemId = null,
    Guid? FacilityItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:write";
}
