using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CancelEncounter;

public sealed record CancelEncounterCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:write";
}
