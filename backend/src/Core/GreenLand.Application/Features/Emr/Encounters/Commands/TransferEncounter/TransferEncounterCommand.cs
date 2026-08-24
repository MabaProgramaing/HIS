using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.TransferEncounter;

public sealed record TransferEncounterCommand(Guid Id, string? Department, string? Location, string Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:write";
}
