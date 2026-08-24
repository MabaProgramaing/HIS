using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;

public sealed record CompleteEncounterCommand(Guid Id, EncounterDispositionType? Disposition = null, string? DispositionNotes = null)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:write";
}
