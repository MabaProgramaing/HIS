using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;

public sealed record CompleteEncounterCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:write";
}
